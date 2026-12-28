using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Common.Networking;

internal interface IWeepCasterProjectile
{
    void OnCasterLost();
    DebuffRewardSource DebuffRewardSource { get; }
}
