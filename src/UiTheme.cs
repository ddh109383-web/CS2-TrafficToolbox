using UnityEngine;

namespace RoadLaneLock
{
 // G56: two panel colour schemes the player picks (setting, or the switch in the panel header).
 // Map overlays follow the same choice: violet for the candy scheme, the game's light blue for the vanilla one.
 internal static class UiTheme
 {
  internal static bool Vanilla=>Mod.Settings!=null&&Mod.Settings.VanillaTheme;
  internal static string Name=>Vanilla?"vanilla":"candy";
  internal static Color32 Accent(byte alpha)=>Vanilla?new Color32(143,208,245,alpha):new Color32(154,127,230,alpha);
  internal static Color Accent(float alpha)=>Accent((byte)Mathf.Clamp(Mathf.RoundToInt(alpha*255f),0,255));
 }
}
