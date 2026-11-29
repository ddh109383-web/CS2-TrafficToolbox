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
  // G61: map colour of each lane rule, matching its tab in the panel (brighter so it reads on the road).
  internal static Color32 Rule(string tab,byte alpha){
   bool v=Vanilla;
   switch(tab){
    case "speed":return v?new Color32(217,189,85,alpha):new Color32(242,205,58,alpha);
    case "yellow":return v?new Color32(163,194,90,alpha):new Color32(168,217,74,alpha);
    case "truck":return v?new Color32(108,199,154,alpha):new Color32(95,211,148,alpha);
    default:return v?new Color32(232,160,112,alpha):new Color32(255,154,92,alpha);
   }
  }
  internal static Color Accent(float alpha)=>Accent((byte)Mathf.Clamp(Mathf.RoundToInt(alpha*255f),0,255));
 }
}
