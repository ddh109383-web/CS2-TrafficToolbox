namespace RoadLaneLock.Core
{
 public static class NavigationSafety
 {
  // Travel direction along a road's curve: 1 toward the start node, 2 toward the end node, 0 standing.
  public static byte Direction(float start,float end)=>(byte)(end>start?2:end<start?1:0);
  // Old save records used 0 for "both directions".
  public static byte RestoreMask(int stored)=>(byte)(stored==0?3:stored);
 }
}
