namespace DbzLotss.RemakeRuntime;

public static partial class PcFieldRenderer
{
    private static bool AppendEscapePlayer(PcSession game,List<(string Id,int X,int Y,bool Flip)> sprites,int family,int group,long clock)
    {
        if(game.State.Story?.Escape is not{} escape)return false;
        var s=game.State;var facing=s.Facing;var flip=facing==3;var groundY=s.Y-escape.DeparturePixels;
        var player=new List<(string,int,int,bool)>();
        void Add(int pose,int yy)
        {
            var id=$"field/player/{family}/{group}/{pose}";
            // Horizontal flight has overlapping OBJ rows. Keep its small
            // pieces so a clipped upper piece reveals the lower piece.
            if(game.Data.FieldFlightArtwork?.EscapePieces?.TryGetValue(id,out var pieces)==true)
                foreach(var piece in pieces)player.Add((piece,s.X,yy,flip));
            else player.Add((id,s.X,yy,flip));
        }
        if(escape.Transition is{Stage:>0} transition)
        {
            // 01:8292 draws the scripted body and a separate floor shadow.
            Add(transition.Pose,s.Y-transition.Offset-12);Add(0,s.Y);
        }
        else if(s.Flying||escape.Phase is >=PcFieldEscapePhase.Depart and <PcFieldEscapePhase.FadeIn)
        {
            // 06:DE93 and native09 both selectC1 before the departure route.
            // A pending stage0 landing still displays that flight, not the
            // uninitialised transition pose/offset. The initial wait retains
            // the flight selected before the item was used.
            var waiting=escape.Phase==PcFieldEscapePhase.Wait;
            var stopped=waiting&&(s.FlightMotion?.Stopped??s.LastMovedTick!=s.Ticks-escape.Timer);
            var fast=!waiting||(s.FlightMotion?.Turbo??s.FastFlightTick==s.Ticks-escape.Timer);
            var phase=(clock&8)!=0?1:0;
            var poses=game.Data.WorldFlight?.StoppedPoses;
            Add((stopped&&poses is{Length:4}?poses[facing]:game.Data.FlyingPoses[facing])+phase,groundY-36+phase);
            if(fast&&(clock&1)!=0)
            {
                var id=PcWorldFlightData.Streak(family,group,facing,stopped);
                if(PcFieldFlightArtwork.Available(game.Data,id))player.Add((id,s.X,groundY-36+phase,false));
            }
            // The departure can leave the map while its camera stays put.
            // Do not turn an out-of-map floor sample into a height0 shadow
            // below the upper edge after the body has departed.
            if((stopped||(clock&1)!=0)&&(uint)groundY<(uint)game.Data.Map(s.Map).Height)
            {
                var height=0;
                if(game.Data.WorldFlight?.Shadows.TryGetValue(s.Map,out var terrain)==true&&
                    (uint)s.X<(uint)(terrain.Columns*32)&&(uint)groundY<(uint)(terrain.Rows*32))
                    height=terrain.Heights[groundY/32*terrain.Columns+s.X/32];
                var displacement=height==1?0:(height*4)&255;
                Add(0,groundY-displacement+8+(height==0?2:0));
            }
        }
        else
        {
            var pose=escape.Phase==PcFieldEscapePhase.AfterLanding?game.Data.WalkingPoses[facing]:
                s.LastMovedTick>=0?game.Data.WalkingPoses[facing]+((s.LastMovedTick&8)!=0?1:0):game.Data.StandingPoses[facing];
            Add(pose,s.Y-(family==1?8:12));
        }
        sprites.InsertRange(0,player);return true;
    }
}
