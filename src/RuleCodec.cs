using System;
using System.Collections.Generic;
using Unity.Entities;
namespace RoadLaneLock.Core
{
 // Lane-change rules and jam-relief directions as saved in the city (the old executor's format).
 public sealed class RuleData
 {
  public readonly Dictionary<Entity,byte> Roads=new Dictionary<Entity,byte>();
  public readonly List<(Entity Road,byte Direction)> Monitors=new List<(Entity,byte)>();
 }
 // Reads and writes the save record of Game.Simulation.RoadLaneLockNavigationSystem.
 // v1: roads without a direction (both ways); v2 adds the direction mask and detours; v3 adds
 // jam-relief directions. The old executor's detours are read and dropped (that executor is gone);
 // new saves always write v3 with no detours. Everything is read into a new RuleData first, so a
 // broken record changes nothing.
 // The reader/writer is passed by ref with ref-taking delegates: the game hands a generic reader that
 // may be a struct, and a copy in a closure would lose its position.
 public delegate int IntReader<R>(ref R r);public delegate Entity EntityReader<R>(ref R r);
 public delegate void IntWriter<W>(ref W w,int v);public delegate void EntityWriter<W>(ref W w,Entity e);
 public static class RuleCodec
 {
  public const int Version=3;
  public static RuleData Read<R>(ref R r,IntReader<R> ri,EntityReader<R> re)
  {
   var data=new RuleData();
   int version=ri(ref r);
   if(version<1||version>3)throw new InvalidOperationException("不支持的道路规则存档版本。");
   int count=ri(ref r);Check(count,100000);
   for(int i=0;i<count;i++)
   {
    var road=re(ref r);int mask=3;
    if(version>=2)mask=ri(ref r);
    Check(mask,3);
    if(road!=Entity.Null)data.Roads[road]=NavigationSafety.RestoreMask(mask);
   }
   count=ri(ref r);Check(count,1000000);
   for(int i=0;i<count;i++)
   {
    re(ref r);int exit=ri(ref r);int length=ri(ref r);Check(length,32);
    for(int n=0;n<length;n++)re(ref r);
    if(length<2||exit<1||exit>=length)throw new InvalidOperationException("绕行记录损坏。");
   }
   if(version>=3)
   {
    count=ri(ref r);Check(count,200000);
    for(int i=0;i<count;i++)
    {
     var road=re(ref r);int dir=ri(ref r);
     if(road!=Entity.Null&&(dir==1||dir==2)&&!data.Monitors.Contains((road,(byte)dir)))data.Monitors.Add((road,(byte)dir));
    }
   }
   return data;
  }
  public static void Write<W>(ref W w,RuleData data,IntWriter<W> wi,EntityWriter<W> we)
  {
   wi(ref w,Version);
   wi(ref w,data.Roads.Count);
   foreach(var pair in data.Roads){we(ref w,pair.Key);wi(ref w,pair.Value);}
   wi(ref w,0);
   wi(ref w,data.Monitors.Count);
   foreach(var m in data.Monitors){we(ref w,m.Road);wi(ref w,m.Direction);}
  }
  static void Check(int value,int max){if(value<0||value>max)throw new InvalidOperationException("道路规则存档长度无效。");}
 }
}
