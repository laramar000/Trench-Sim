using System.Collections.Immutable;
using Rules.Core.Geometry;
using Rules.Core.State;

namespace Rules.Core.Events;

// Don't Breathe (U179). A live Gas Mine Marker has gone off: a Gas Cloud Marker takes its place and each model within 6"
// of its centre (Breathers, in id order) takes 1 BLOOD MARKER.
public sealed record GasCloudRose(string Cloud, string Mine, Point2 At, ImmutableArray<ModelId> Breathers) : GameEvent;

// A model Activated within 6" of a Gas Cloud Marker's centre takes 1 BLOOD MARKER.
public sealed record GasBreathed(ModelId Model) : GameEvent;

// At the end of the game each player scores 4 VP per Bunker it controls.
public sealed record BunkersScored(int One, int Two) : GameEvent;
