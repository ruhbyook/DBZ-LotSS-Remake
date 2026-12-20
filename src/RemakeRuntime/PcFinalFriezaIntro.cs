// SPDX-License-Identifier: GPL-3.0-only
// Affine sampling follows the existing bsnes-derived PC opening renderer.
// Resolved offline from the original class-two camera. No ROM tables,
// instruction stream or machine state are read by the player.
namespace DbzLotss.RemakeRuntime;
public readonly record struct PcFinalIntroView(int Scale,int ScrollY);
public static class PcFinalFriezaIntro
{
    public const string AudioCue="story-final-frieza-intro";
    public const int Height=224;
    public const int SoundFrame=33;
    private static readonly PcFinalIntroView[] frames=[
        new(1024,65472),
        new(1024,65473),
        new(1008,65474),
        new(992,65475),
        new(976,65476),
        new(960,65477),
        new(944,65478),
        new(928,65479),
        new(912,65480),
        new(896,65481),
        new(880,65482),
        new(864,65483),
        new(848,65484),
        new(832,65485),
        new(816,65486),
        new(800,65487),
        new(784,65488),
        new(768,65489),
        new(752,65490),
        new(736,65491),
        new(720,65492),
        new(704,65493),
        new(688,65494),
        new(672,65495),
        new(656,65496),
        new(640,65497),
        new(624,65498),
        new(608,65499),
        new(592,65500),
        new(576,65501),
        new(560,65502),
        new(544,65503),
        new(528,65504),
        new(512,65505),
        new(496,65506),
        new(480,65507),
        new(464,65508),
        new(448,65509),
        new(432,65510),
        new(416,65511),
        new(400,65512),
        new(384,65513),
        new(368,65514),
        new(352,65515),
        new(336,65516),
        new(320,65517),
        new(304,65518),
        new(296,65519),
        new(288,65520),
        new(280,65521),
        new(272,65522),
        new(264,65523),
        new(260,65524),
        new(256,65525),
        new(252,65526),
        new(250,65527),
        new(248,65528),
        new(246,65529),
        new(244,65530),
        new(242,65531),
        new(240,65532),
        new(238,65533),
        new(234,65534),
        new(230,65535),
        new(226,65535),
        new(222,65535),
        new(218,65535),
        new(214,65535),
        new(210,65535),
        new(206,65535),
        new(202,65535),
        new(198,65535),
        new(194,65535),
        new(190,65535),
        new(186,65535),
        new(178,65535),
        new(170,65535),
        new(162,65535),
        new(154,65535),
        new(146,65535),
        new(130,65535),
        new(114,65535),
        new(98,65535),
        new(74,65535),
        new(50,65535),
        new(26,65535)
    ];
    public static int FrameCount=>frames.Length;
    public static PcFinalIntroView View(int frame)=>(uint)frame<frames.Length?frames[frame]:throw new ArgumentOutOfRangeException(nameof(frame));
    public static byte[] Render(PcContent content,int frame)
    {
        var view=View(frame);var scale=view.Scale;var source=content.Pixels(content.Data.EarthParty.ApproachImage);
        var result=new byte[256*Height*4];
        int Signed13(int value)=>(value&4096)!=0?(value&8191)-8192:value&8191;
        int Clip(int value)=>(value&8192)!=0?value|~1023:value&1023;
        var dx=Clip(-128);var dy=Clip(Signed13(view.ScrollY)-128);
        var sx=((scale*dx)&~63)+(128<<8);
        for(var y=0;y<Height;y++)
        {
            var sy=((scale*dy)&~63)+((scale*(y+1))&~63)+(128<<8);
            for(var x=0;x<256;x++)source.AsSpan(((((sy>>8)&1023)*1024+(((sx+scale*x)>>8)&1023))*4),4).CopyTo(result.AsSpan((y*256+x)*4,4));
        }
        var overlay=content.Pixels(content.Data.EarthParty.ApproachOverlays[frame%12]);
        for(var at=0;at<result.Length;at+=4)if(overlay[at+3]!=0)overlay.AsSpan(at,4).CopyTo(result.AsSpan(at,4));
        return result;
    }
}
public sealed partial class PcSession
{
    public bool FinalFriezaIntroActive=>State.Story?.FinalFrieza is{Phase:PcFinalFriezaPhase.IntroDelay,IntroFrame:not null};
}
