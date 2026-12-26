namespace YAMI.Core;

public sealed record QueuedGraveyardCandidate(CardTarget Target, int SourceIndex, Card Card);
