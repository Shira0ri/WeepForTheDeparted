using System.Runtime.InteropServices;

namespace WeepForTheDeparted.Common.Systems;

[StructLayout(LayoutKind.Auto)]
internal readonly record struct DebuffMutation(ulong Lifetime, ulong Sequence);
