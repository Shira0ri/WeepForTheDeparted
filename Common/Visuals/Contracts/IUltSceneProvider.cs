using Terraria;
using WeepForTheDeparted.Common.Visuals.Ult3D;

namespace WeepForTheDeparted.Common.Visuals;

internal interface IUltSceneProvider
{
    bool IsRenderActive { get; }
    int RenderOwnerSlot { get; }
    Player? RenderOwner { get; }
    Ult3DScene Scene { get; }
    void SyncScene();
}
