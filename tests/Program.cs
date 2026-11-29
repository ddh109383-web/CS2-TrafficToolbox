using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using Game.Prefabs;
using RoadLaneLock;

class Program
{
 static void Main()
 {
  AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>{
   var path=Path.Combine(Environment.GetEnvironmentVariable("CSII_MANAGEDPATH",EnvironmentVariableTarget.User),new AssemblyName(e.Name).Name+".dll");
   return File.Exists(path)?Assembly.LoadFrom(path):null;
  };
  Run();
 }
 static int checks;
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);checks++;}
 [MethodImpl(MethodImplOptions.NoInlining)] static void Run()
 {
  var input=new[]{
   new NetCompositionLane {m_Index=7,m_Group=2,m_Flags=LaneFlags.Road|LaneFlags.Master},
   new NetCompositionLane {m_Index=8,m_Group=2,m_Flags=LaneFlags.Road|LaneFlags.Slave},
   new NetCompositionLane {m_Index=9,m_Group=2,m_Flags=LaneFlags.Road|LaneFlags.Slave|LaneFlags.Invert},
   new NetCompositionLane {m_Index=10,m_Flags=LaneFlags.Pedestrian},
   new NetCompositionLane {m_Index=11,m_Flags=LaneFlags.Parking}
  };
  var output=CompositionPlan.Create(input);
  Check(output.Length==4,"remove only master placeholder");
  Check(output[0].m_Index==8&&output[1].m_Index==9,"preserve real lane identity");
  Check((output[0].m_Flags&(LaneFlags.Master|LaneFlags.Slave))==0,"individual forward lane");
  Check(output[1].m_Flags==(LaneFlags.Road|LaneFlags.Invert),"preserve reverse direction");
  Check(output[2].m_Flags==LaneFlags.Pedestrian&&output[3].m_Flags==LaneFlags.Parking,"preserve pedestrian and parking lanes");
  Check((input[1].m_Flags&LaneFlags.Slave)!=0,"source untouched");
  var again=CompositionPlan.Create(output);Check(again.Length==output.Length,"idempotent");
  input[1].m_Flags|=LaneFlags.Track;bool refused=false;
  try{CompositionPlan.Create(input);}catch(InvalidOperationException){refused=true;}Check(refused,"refuse shared track");
  Console.WriteLine(checks+" composition transformation checks passed (NOT an in-game traffic test)");
  RuleCodecChecks();
 }
 // Save record of the lane-change rules (RoadLaneLock.Core.RuleCodec): v1, v2 and v3 records as the
 // old executor wrote them, read back and written again. Offline field checks only; the in-game save
 // callback and type key are checked with a real old city.
 sealed class Tape{public readonly System.Collections.Generic.List<object> Items=new System.Collections.Generic.List<object>();public int Pos;}
 static int ReadInt(ref Tape t)=>(int)t.Items[t.Pos++];
 static Unity.Entities.Entity ReadEntity(ref Tape t)=>(Unity.Entities.Entity)t.Items[t.Pos++];
 static void WriteInt(ref Tape t,int v)=>t.Items.Add(v);
 static void WriteEntity(ref Tape t,Unity.Entities.Entity e)=>t.Items.Add(e);
 static Unity.Entities.Entity E(int i)=>new Unity.Entities.Entity{Index=i,Version=1};
 static RoadLaneLock.Core.RuleData Load(params object[] items){var t=new Tape();t.Items.AddRange(items);var d=RoadLaneLock.Core.RuleCodec.Read(ref t,ReadInt,ReadEntity);Check(t.Pos==t.Items.Count,"whole record consumed");return d;}
 static byte Mask(RoadLaneLock.Core.RuleData d,Unity.Entities.Entity r)=>d.Roads.TryGetValue(r,out var m)?m:(byte)0;
 static void RuleCodecChecks()
 {
  int before=checks;
  Unity.Entities.Entity A=E(10),B=E(11),C=E(12),V=E(90),L1=E(91),L2=E(92);
  var v1=Load(1,1,A,0);
  Check(Mask(v1,A)==3,"v1 road restored both ways");Check(v1.Monitors.Count==0,"v1 no monitors");
  var v2=Load(2,2,A,0,B,1,1,V,1,2,L1,L2);
  Check(Mask(v2,A)==3,"v2 mask 0 restored to 3");Check(Mask(v2,B)==1,"v2 one direction kept");Check(v2.Monitors.Count==0,"v2 detour skipped");
  var v3=Load(3,2,A,2,B,3,0,2,A,1,C,2);
  Check(Mask(v3,A)==2&&Mask(v3,B)==3,"v3 rules");Check(v3.Monitors.Count==2&&v3.Monitors.Contains((A,1))&&v3.Monitors.Contains((C,2)),"v3 monitors");
  var mixed=Load(3,1,A,1,1,V,1,2,L1,L2,1,B,2);
  Check(Mask(mixed,A)==1&&mixed.Monitors.Count==1&&mixed.Monitors[0]==(B,2),"v3 detour skipped, monitors read");
  var tape=new Tape();RoadLaneLock.Core.RuleCodec.Write(ref tape,v3,WriteInt,WriteEntity);
  Check((int)tape.Items[0]==3,"writes v3");
  var again=Load(tape.Items.ToArray());
  Check(again.Roads.Count==v3.Roads.Count&&Mask(again,A)==2&&Mask(again,B)==3&&again.Monitors.Count==2,"round trip");
  bool refused=false;try{Load(4,0,0);}catch(InvalidOperationException){refused=true;}Check(refused,"unknown version refused");
  refused=false;try{Load(3,1,A,7,0,0);}catch(InvalidOperationException){refused=true;}Check(refused,"bad mask refused");
  refused=false;try{Load(2,0,1,V,0,1,L1);}catch(InvalidOperationException){refused=true;}Check(refused,"broken detour refused");
  Console.WriteLine((checks-before)+" rule save record checks passed (offline, NOT an in-game save test)");
 }
}
