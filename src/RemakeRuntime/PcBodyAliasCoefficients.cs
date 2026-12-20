namespace DbzLotss.RemakeRuntime;

// Scalar gameplay coefficients for the original dummy/healer bodies when a
// repeated Body Change moves them to an enemy slot. These are typed values,
// not an original bank or runtime reader.02:BE42/BE83;03:8E53 proposal/rescan.
internal static class PcBodyAliasCoefficients
{
    internal static PcActionCoefficients ForKey(int actor,int key)=>(actor,key) switch
    {
        (84,0x23)=>new(49,14),
        (84,0x30)=>new(35,255),
        (84,0x31)=>new(16,14),
        (84,0x38)=>new(255,10),
        (84,0x39)=>new(255,30),
        (84,0x3A)=>new(3,4),
        (84,0x3B)=>new(14,1),
        (84,0x3C)=>new(12,2),
        (84,0x3D)=>new(10,3),
        (84,0x3E)=>new(255,8),
        (84,0x7F)=>new(1,0),
        (97,0x23)=>new(49,255),
        (97,0x30)=>new(35,4),
        (97,0x31)=>new(16,255),
        (97,0x38)=>new(255,12),
        (97,0x39)=>new(255,12),
        (97,0x3A)=>new(3,14),
        (97,0x3B)=>new(14,4),
        (97,0x3C)=>new(3,15),
        (97,0x3D)=>new(10,0),
        (97,0x3E)=>new(255,24),
        (97,0x7F)=>new(1,255),
        _=>throw new InvalidDataException("Unresolved later-body action coefficient.")
    };
    internal static PcActionCoefficients ForIndex(int actor,int index)=>(actor,index) switch
    {
        (84,0)=>new(0,0),
        (84,1)=>new(0,1),
        (84,2)=>new(0,16),
        (97,0)=>new(0,0),
        (97,1)=>new(0,6),
        (97,2)=>new(0,1),
        _=>throw new InvalidDataException("Unresolved later-body fallback coefficient.")
    };
}
