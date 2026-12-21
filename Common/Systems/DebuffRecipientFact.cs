namespace WeepForTheDeparted.Common.Systems;

internal readonly record struct DebuffRecipientFact(
    int Player,
    bool Eligible,
    bool Hostile,
    int Team,
    bool InRange
);
