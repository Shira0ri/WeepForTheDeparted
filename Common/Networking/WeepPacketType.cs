using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.GlobalProjectiles;
using WeepForTheDeparted.Common.Players;

namespace WeepForTheDeparted.Common.Networking;

internal enum WeepPacketType : byte
{
    LoadoutRequest = 1,
    ActionInput = 2,
    PlayerState = 3,
    DomainState = 4,
    UltimateState = 5,
    TimeStopState = 6,
    FleetingStepState = 7,
    FleetingProjectileState = 8,
    DismemberCut = 9,
    PresentationCue = 10,
    PlayerVitals = 11,
    TimeStopProjectileState = 12,
    AlliedDebuff = 13,
    SpatialPortalState = 14,
}
