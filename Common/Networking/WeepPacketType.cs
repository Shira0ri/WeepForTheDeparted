namespace WeepForTheDeparted.Common.Networking;

internal enum WeepPacketType : byte
{
    LoadoutRequest = 1,
    ActionInput = 2,
    PlayerState = 3,
    DomainState = 4,
    UltimateState = 5,
    FleetingStepState = 7,
    FleetingProjectileState = 8,
    DismemberCut = 9,
    PresentationCue = 10,
    PlayerVitals = 11,
    AlliedDebuff = 13,
}
