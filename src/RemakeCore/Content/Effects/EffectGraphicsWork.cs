namespace DbzLotss.RemakeCore.Content.Effects;

// A scene owner can budget media preparation separately from its game ticks.
// This describes an asset operation, without executing an original processor.
// Destination is the logical output cursor, relative for retained actor blocks.
public readonly record struct EffectGraphicsWork(int Source, int Destination, int Bytes, bool Planar);
