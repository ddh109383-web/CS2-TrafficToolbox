using System;
using System.Collections.Generic;
using Colossal.Mathematics;
using Colossal.UI.Binding;
using Game.Net;
using Newtonsoft.Json;
using Unity.Entities;
using Unity.Mathematics;

namespace RoadLaneLock
{
 // 车道规则 page (lane change, speed limit, double yellow, lane bans per vehicle kind: one rule edited at a
 // time, chosen with the switcher) and 路口规则 page (closing a junction's pedestrian crossings).
 public partial class RuleUISystem
 {
  static readonly string[] laneTabs={"lane","speed","yellow","truck"};
  string laneNotice;float laneNoticeUntil;
  string laneTab="lane";
  ValueBinding<string> themeBinding;
  // Keeps the panel in step when the setting is changed on the options screen.
  void SyncTheme(){if(themeBinding!=null&&themeBinding.value!=UiTheme.Name)themeBinding.Update(UiTheme.Name);}
  bool junctionOpen;
  RoadRules rules;
  RoadRules Rules=>rules??=World.GetOrCreateSystemManaged<RoadRules>();
  sealed class RuleChange{public string Session{get;set;}public int Index{get;set;}public int Version{get;set;}public byte Direction{get;set;}public int Lane{get;set;}public int Value{get;set;}public bool Enable{get;set;}}

  bool ReadChange(string json,out RuleChange c,out Entity road)
  {
   c=null;road=picker.Selected;
   if(json==null||json.Length>512)return false;
   try{c=JsonConvert.DeserializeObject<RuleChange>(json);}catch{return false;}
   return c!=null&&c.Session==session&&c.Index==road.Index&&c.Version==road.Version&&RoadInspector.IsRoad(EntityManager,road);
  }
  bool ReadNode(string json,out RuleChange c,out Entity node)
  {
   c=null;node=Entity.Null;
   if(json==null||json.Length>512)return false;
   try{c=JsonConvert.DeserializeObject<RuleChange>(json);}catch{return false;}
   if(c==null||c.Session!=session||c.Index<=0)return false;
   node=new Entity{Index=c.Index,Version=c.Version};
   return EntityManager.Exists(node)&&EntityManager.HasComponent<Node>(node);
  }

  void InitLaneRules()
  {
   // G56: colour scheme, shared with the setting; the panel header switch changes it on the spot.
   AddBinding(themeBinding=new ValueBinding<string>("RoadLaneLock","theme",UiTheme.Name));
   AddBinding(new TriggerBinding<string>("RoadLaneLock","setTheme",name=>{if(Mod.Settings==null)return;Mod.Settings.VanillaTheme=name=="vanilla";Mod.Settings.ApplyAndSave();themeBinding.Update(UiTheme.Name);}));
   AddBinding(new TriggerBinding<string>("RoadLaneLock","laneTab",tab=>{if(Array.IndexOf(laneTabs,tab)>=0){laneTab=tab;Publish();}}));
   AddBinding(new TriggerBinding<string>("RoadLaneLock","setSpeed",json=>{
    if(!ReadChange(json,out var c,out var road))return;
    Rules.SetSpeed(road,math.clamp(c.Value,0,200));NoteEffect(road,"限速",c.Value>0);Publish();
   }));

   // G37: speed limit for every road between two junctions.
   AddBinding(new TriggerBinding<bool>("RoadLaneLock","speedRange",on=>{if(on){laneTab="speed";picker.BeginRange();}else picker.Begin();Publish();}));
   AddBinding(new TriggerBinding("RoadLaneLock","rangeReset",()=>{picker.ResetRange();Publish();}));
   AddBinding(new TriggerBinding<string>("RoadLaneLock","setRangeSpeed",json=>{
    RuleChange c=null;if(json==null||json.Length>512)return;try{c=JsonConvert.DeserializeObject<RuleChange>(json);}catch{return;}
    if(c==null||c.Session!=session||!picker.RangeMode)return;
    var roads=RangeRoads();if(roads.Count==0)return;
    int v=math.clamp(c.Value,0,200);
    foreach(var road in roads)Rules.SetSpeed(road,v);
    NoteEffect(roads[0],"限速",v>0);
    Mod.Log.Info("限速范围 "+roads.Count+" 段："+v);
    Publish();
   }));
   AddBinding(new TriggerBinding<string>("RoadLaneLock","setDoubleYellow",json=>{if(ReadChange(json,out var c,out var road)){Rules.SetDoubleYellow(road,c.Enable);NoteEffect(road,"双黄线",c.Enable);Publish();}}));
   // 限行: Value = one vehicle kind bit (RoadRules.Kinds), Enable = banned.
   AddBinding(new TriggerBinding<string>("RoadLaneLock","setLaneBan",json=>{
    if(!ReadChange(json,out var c,out var road)||(c.Direction!=1&&c.Direction!=2)||c.Lane<0||c.Lane>15||c.Value<1||c.Value>255)return;
    var refused=Rules.SetLaneBan(road,c.Direction,c.Lane,(byte)c.Value,c.Enable);
    if(refused!=null)
    {
     int k=Array.IndexOf(RoadRules.Kinds,(byte)c.Value);
     if(refused=="整段禁私家车")
     {
      laneNotice=L.T("整段禁私家车：原版寻路会绕开这个方向；货车、摩托车也一并禁行");
      laneNoticeUntil=UnityEngine.Time.unscaledTime+6f;
      NoteEffect(road,"限行",true);
     }
     else
     {
      laneNotice=k>=0&&refused.StartsWith("每个方向")?L.F("每个方向至少留一条车道给{0}",L.T(RoadRules.KindNames[k])):L.T(refused);
      laneNoticeUntil=UnityEngine.Time.unscaledTime+4f;
     }
    }
    else{laneNotice=null;NoteEffect(road,"限行",Rules.LaneBans.ContainsKey(road));}
    Publish();
   }));
   AddBinding(new TriggerBinding("RoadLaneLock","showJunction",()=>{TakeStats();parkingOpen=false;monitorOpen=false;transitOpen=false;viewingVehicles=false;picker.BeginNodes();junctionOpen=true;Publish();}));
   AddBinding(new TriggerBinding<string>("RoadLaneLock","junctionRule",json=>{
    if(!junctionOpen||!ReadNode(json,out var c,out var node)||node!=picker.SelectedNode)return;
    Rules.SetNoCrossing(node,c.Enable);NoteEffect(node,"禁止行人过街",c.Enable);Publish();
   }));
   AddBinding(new TriggerBinding<string>("RoadLaneLock","junctionQueue",json=>{
    if(!junctionOpen||!ReadNode(json,out var c,out var node)||node!=picker.SelectedNode)return;
    Rules.SetQueueInside(node,c.Enable);NoteEffect(node,"车辆进路口排队",c.Enable);Publish();
   }));
   AddBinding(new TriggerBinding<string>("RoadLaneLock","removeJunction",json=>{if(ReadNode(json,out var c,out var node)){Rules.SetNoCrossing(node,false);Rules.SetQueueInside(node,false);Publish();}}));
   AddBinding(new TriggerBinding<string>("RoadLaneLock","focusJunction",json=>{if(ReadNode(json,out var c,out var node))MoveCamera(EntityManager.GetComponentData<Node>(node).m_Position);}));
  }

  // The roads between the two chosen junctions: shortest way along roads (Dijkstra on length), roads
  // that keep the start road's name cost less so the search follows the same street. Up to ~10 km.
  readonly List<Entity> rangeRoads=new List<Entity>(),rangeKey=new List<Entity>(),leg=new List<Entity>();
  bool rangeBroken;
  // The stretch through every clicked junction in turn; empty when any leg has no road between.
  List<Entity> RangeRoads()
  {
   var pts=picker.RangePoints;
   bool same=pts.Count==rangeKey.Count;for(int i=0;same&&i<pts.Count;i++)same=pts[i]==rangeKey[i];
   if(same&&rangeRoads.TrueForAll(e=>EntityManager.Exists(e)&&!EntityManager.HasComponent<Game.Common.Deleted>(e)))return rangeRoads;
   rangeKey.Clear();rangeKey.AddRange(pts);rangeRoads.Clear();rangeBroken=false;
   for(int i=1;i<pts.Count;i++)
   {
    Leg(pts[i-1],pts[i]);
    if(leg.Count==0){rangeRoads.Clear();rangeBroken=true;break;}
    foreach(var e in leg)if(!rangeRoads.Contains(e))rangeRoads.Add(e);
   }
   if(rangeRoads.Count>400){rangeRoads.Clear();rangeBroken=true;}
   return rangeRoads;
  }
  void Leg(Entity a,Entity b)
  {
   var rangeRoads=leg;rangeRoads.Clear();
   if(a==Entity.Null||b==Entity.Null||!EntityManager.Exists(a)||!EntityManager.Exists(b))return;
   string preferred=null;
   var dist=new Dictionary<Entity,float>{[a]=0};var via=new Dictionary<Entity,Entity>();
   var open=new List<Entity>{a};var done=new HashSet<Entity>();
   while(open.Count>0)
   {
    int bi=0;for(int i=1;i<open.Count;i++)if(dist[open[i]]<dist[open[bi]])bi=i;
    var node=open[bi];open.RemoveAt(bi);
    if(!done.Add(node))continue;
    if(node==b||dist[node]>10000f||done.Count>4000)break;
    if(!EntityManager.HasBuffer<ConnectedEdge>(node))continue;
    foreach(var c in EntityManager.GetBuffer<ConnectedEdge>(node,true))
    {
     var e=c.m_Edge;
     if(!RoadInspector.IsRoad(EntityManager,e)||!EntityManager.HasComponent<Edge>(e)||!EntityManager.HasComponent<Curve>(e))continue;
     var edge=EntityManager.GetComponentData<Edge>(e);
     var other=edge.m_Start==node?edge.m_End:edge.m_Start;
     if(done.Contains(other))continue;
     var name=RoadName(e);
     float cost=EntityManager.GetComponentData<Curve>(e).m_Length*(preferred!=null&&name!=preferred?1.6f:1f);
     float d=dist[node]+cost;
     if(!dist.TryGetValue(other,out var old)||d<old){dist[other]=d;via[other]=e;open.Add(other);}
    }
    if(node==a)preferred=NearestName(a,b);
   }
   if(!via.ContainsKey(b))return;
   for(var n=b;n!=a;)
   {
    var e=via[n];rangeRoads.Add(e);
    var edge=EntityManager.GetComponentData<Edge>(e);n=edge.m_Start==n?edge.m_End:edge.m_Start;
    if(rangeRoads.Count>400){rangeRoads.Clear();break;}
   }
   rangeRoads.Reverse();
  }
  // Name of the road leaving the start junction that points most toward the end junction.
  string NearestName(Entity a,Entity b)
  {
   if(!EntityManager.HasComponent<Node>(a)||!EntityManager.HasComponent<Node>(b)||!EntityManager.HasBuffer<ConnectedEdge>(a))return null;
   var pa=EntityManager.GetComponentData<Node>(a).m_Position;var toward=math.normalizesafe((EntityManager.GetComponentData<Node>(b).m_Position-pa).xz);
   string best=null;float score=-2;
   foreach(var c in EntityManager.GetBuffer<ConnectedEdge>(a,true))
   {
    var e=c.m_Edge;if(!RoadInspector.IsRoad(EntityManager,e)||!EntityManager.HasComponent<Curve>(e))continue;
    var curve=EntityManager.GetComponentData<Curve>(e).m_Bezier;
    var far=math.distancesq(curve.a,pa)<math.distancesq(curve.d,pa)?curve.d:curve.a;
    float sc=math.dot(math.normalizesafe((far-pa).xz),toward);
    if(sc>score){score=sc;best=RoadName(e);}
   }
   return best;
  }
  object RangeInfo()
  {
   string Place(Entity n)=>n!=Entity.Null&&EntityManager.Exists(n)?PlaceName(n):null;
   var roads=RangeRoads();
   int speed=-1;float length=0;var names=new List<string>();
   foreach(var road in roads)
   {
    Rules.Speed.TryGetValue(road,out int v);speed=speed<0?v:(speed==v?v:-2);
    if(EntityManager.HasComponent<Curve>(road))length+=EntityManager.GetComponentData<Curve>(road).m_Length;
    var n=RoadName(road);if(!string.IsNullOrEmpty(n)&&!names.Contains(n))names.Add(n);
   }
   return new{On=true,Hover=Place(picker.HoveredNode),Start=Place(picker.RangeStart),End=Place(picker.RangeEnd),Stops=math.max(0,picker.RangePoints.Count-2),
    Roads=roads.Count,Length=(int)math.round(length),Names=names.Count>3?names.GetRange(0,3):names,MoreNames=math.max(0,names.Count-3),
    Speed=speed<0?0:speed,Mixed=speed==-2,Default=roads.Count>0?Rules.DefaultSpeed(roads[0]):0,
    Missing=picker.RangeEnd!=Entity.Null&&(roads.Count==0||rangeBroken)};
  }
  void DrawRangeOverlay()
  {
   var buffer=World.GetOrCreateSystemManaged<Game.Rendering.OverlayRenderSystem>().GetBuffer(out var writer);
   writer.Complete();
   var blue=UiTheme.Accent((byte)225);
   foreach(var road in RangeRoads())
    if(EntityManager.HasComponent<EdgeGeometry>(road))
    {
     var g=EntityManager.GetComponentData<EdgeGeometry>(road);
     buffer.DrawCurve(blue,g.m_Start.m_Left,1.4f);buffer.DrawCurve(blue,g.m_End.m_Left,1.4f);buffer.DrawCurve(blue,g.m_Start.m_Right,1.4f);buffer.DrawCurve(blue,g.m_End.m_Right,1.4f);
    }
   DrawPickableNodes(buffer);
   foreach(var road in Rules.Speed.Keys)if(EntityManager.HasComponent<Curve>(road))buffer.DrawCurve(new UnityEngine.Color32(120,190,255,110),EntityManager.GetComponentData<Curve>(road).m_Bezier,1f);
   void Ring(Entity node,UnityEngine.Color32 color,float size)
   {
    if(node==Entity.Null||!EntityManager.Exists(node)||!EntityManager.HasComponent<Node>(node))return;
    buffer.DrawCircle(color,new UnityEngine.Color32(color.r,color.g,color.b,30),1.1f,0,new float2(0,1),EntityManager.GetComponentData<Node>(node).m_Position,size);
   }
   Ring(picker.HoveredNode,new UnityEngine.Color32(255,255,255,170),22f);
   var cyan=new UnityEngine.Color32(92,230,223,240);
   foreach(var p in picker.RangePoints)Ring(p,cyan,p==picker.RangeStart||p==picker.RangeEnd?24f:18f);
  }
  // G45, like Network Tools: every road junction in view shows a white dot, so the player sees where to
  // click. The candidates are refreshed twice a second (nearest 600 within 2.5 km in front of the camera).
  readonly List<float3> nodeDots=new List<float3>();
  EntityQuery nodeQuery;int nodeDotsFrame=-1000;
  void DrawPickableNodes(Game.Rendering.OverlayRenderSystem.Buffer buffer)
  {
   var camera=World.GetExistingSystemManaged<Game.Rendering.CameraUpdateSystem>()?.activeCamera;
   if(camera==null)return;
   var eye=(float3)camera.transform.position;
   if(UnityEngine.Time.frameCount-nodeDotsFrame>30)
   {
    nodeDotsFrame=UnityEngine.Time.frameCount;nodeDots.Clear();
    if(nodeQuery==default)nodeQuery=GetEntityQuery(new EntityQueryDesc{All=new[]{ComponentType.ReadOnly<Node>(),ComponentType.ReadOnly<ConnectedEdge>()},None=new[]{ComponentType.ReadOnly<Game.Common.Deleted>(),ComponentType.ReadOnly<Game.Tools.Temp>(),ComponentType.ReadOnly<Game.Common.Owner>()}});
    var found=new List<(float d,float3 p)>();
    using(var nodes=nodeQuery.ToEntityArray(Unity.Collections.Allocator.Temp))
    foreach(var n in nodes)
    {
     var p=EntityManager.GetComponentData<Node>(n).m_Position;
     float d=math.distance(p,eye);if(d>2500f)continue;
     var v=camera.WorldToViewportPoint(p);if(v.z<=0||v.x<-0.05f||v.x>1.05f||v.y<-0.05f||v.y>1.05f)continue;
     bool road=false;
     foreach(var c in EntityManager.GetBuffer<ConnectedEdge>(n,true))if(RoadInspector.IsRoad(EntityManager,c.m_Edge)){road=true;break;}
     if(road)found.Add((d,p));
    }
    found.Sort((x,y)=>x.d.CompareTo(y.d));
    for(int i=0;i<found.Count&&i<600;i++)nodeDots.Add(found[i].p);
   }
   var white=new UnityEngine.Color32(240,244,248,210);
   foreach(var p in nodeDots)
   {
    float size=math.clamp(math.distance(p,eye)*0.012f,3f,26f);
    buffer.DrawCircle(white,white,0f,0,new float2(0,1),p,size);
   }
  }

  // Settings of the selected road for the 车道规则 page.
  object LaneRulesFor(Entity road)
  {
   var r=Rules;
   r.Speed.TryGetValue(road,out int speed);
   var extras=SelectedRoadExtrasDictionary(road);
   var bans=new List<object>();
   int directions=0,banned=0;
   for(byte d=1;d<=2;d++)
   {
    int count=r.LaneGroups(road,d).Count;
    if(count==0)continue;
    directions++;
    var masks=new int[count];
    for(int i=0;i<count;i++){masks[i]=r.Banned(road,d,i);if(masks[i]!=0)banned++;}
    extras.TryGetValue(d,out var toward);
    bans.Add(new{Direction=d,Toward=toward,Lanes=masks,Whole=(int)r.WholeBan(road,d)});
   }
   if(laneNotice!=null&&UnityEngine.Time.unscaledTime>laneNoticeUntil)laneNotice=null;
   int mask=runtime.Executor.DirectionMask(road);
   return new{Speed=speed,DefaultSpeed=r.DefaultSpeed(road),DoubleYellow=r.DoubleYellow.Contains(road),TwoWay=directions==2,Bans=bans,BannedLanes=banned,
    Kinds=RoadRules.Kinds,KindNames=RoadRules.KindNames,Notice=laneNotice,
    Active=new{Lane=mask!=0,Speed=speed>0,Yellow=r.DoubleYellow.Contains(road),Truck=r.LaneBans.ContainsKey(road)}};
  }

  // Screen points for the 限行 buttons on each lane of the chosen road. G49: not fixed at the lane's middle,
  // which leaves the screen when zoomed in close; the icons sit around the lane's visible point nearest the
  // screen centre, and a lane is skipped only when none of it is in view.
  static float VisibleT(Bezier4x3 c,UnityEngine.Camera camera,float lo,float hi)
  {
   float bestT=-1,bestD=float.MaxValue;
   for(int k=0;k<=18;k++)
   {
    float t=math.lerp(lo,hi,k/18f);
    var v=camera.WorldToViewportPoint(MathUtils.Position(c,t));
    if(v.z<=0||v.x<.04f||v.x>.96f||v.y<.04f||v.y>.96f)continue;
    float d=(v.x-.5f)*(v.x-.5f)+(v.y-.5f)*(v.y-.5f);
    if(d<bestD){bestD=d;bestT=t;}
   }
   return bestT;
  }
  object LaneAnchors(Entity road,UnityEngine.Camera camera)
  {
   if(camera==null||!RoadInspector.IsRoad(EntityManager,road))return null;
   var list=new List<object>();
   // G64: one place on the road for every lane. Each lane used to pick its own visible point nearest
   // the screen centre, so once the camera turned the lanes picked different places and the icon
   // columns slid apart. Now the point is picked once on the road's centre line and each lane uses
   // its own nearest point to it (lanes of the other direction run the other way).
   float3? roadPoint=null;
   if(EntityManager.HasComponent<Curve>(road))
   {
    var rc=EntityManager.GetComponentData<Curve>(road).m_Bezier;
    float rt=VisibleT(rc,camera,.1f,.9f);if(rt<0)rt=VisibleT(rc,camera,.02f,.98f);
    if(rt>=0)roadPoint=MathUtils.Position(rc,rt);
   }
   for(byte d=1;d<=2;d++)
   {
    var groups=Rules.LaneGroups(road,d);
    for(int i=0;i<groups.Count;i++)
    {
     Entity longest=Entity.Null;float best=-1;
     foreach(var lane in groups[i]){float l=EntityManager.GetComponentData<Curve>(lane).m_Length;if(l>best){best=l;longest=lane;}}
     var c=EntityManager.GetComponentData<Curve>(longest).m_Bezier;
     // One spot per vehicle kind, laid along the lane centre line (about 4 m apart) around the visible
     // point nearest the screen centre, each projected on its own so the icons follow the perspective.
     int n=RoadRules.Kinds.Length;float step=math.min(4f,best*.9f/n);
     float half=math.min(.45f,(n-1)*.5f*step/math.max(best,1f));
     float lo=math.max(.05f,half),hi=math.min(.95f,1f-half);if(lo>hi){lo=.02f;hi=.98f;}
     float tc;
     if(roadPoint.HasValue){MathUtils.Distance(c.xz,roadPoint.Value.xz,out float tl);tc=math.clamp(tl,lo,hi);}
     else{tc=VisibleT(c,camera,lo,hi);if(tc<0)tc=VisibleT(c,camera,.02f,.98f);}
     if(tc<0)continue;
     var p=MathUtils.Position(c,tc);
     var point=Project(new RoadPickTool.Anchor{Center=p,Ahead=p+math.normalizesafe(MathUtils.Tangent(c,tc))*5f},camera);
     var spots=new object[n];
     for(int k=0;k<n;k++)
     {
      float t=math.clamp(tc+(k-(n-1)*.5f)*step/math.max(best,1f),.02f,.98f);
      var q=MathUtils.Position(c,t);
      spots[k]=Project(new RoadPickTool.Anchor{Center=q,Ahead=q+math.normalizesafe(MathUtils.Tangent(c,t))*5f},camera);
     }
     if(point!=null)list.Add(new{D=d,I=i,P=point,K=spots});
    }
   }
   return list;
  }

  Dictionary<byte,string> SelectedRoadExtrasDictionary(Entity road)
  {
   var result=new Dictionary<byte,string>();
   if(!EntityManager.HasComponent<Edge>(road))return result;
   var edge=EntityManager.GetComponentData<Edge>(road);
   string Toward(Entity node,Entity except)
   {
    if(!EntityManager.HasBuffer<ConnectedEdge>(node))return null;
    foreach(var c in EntityManager.GetBuffer<ConnectedEdge>(node,true))
     if(c.m_Edge!=except&&RoadInspector.IsRoad(EntityManager,c.m_Edge)){var n=RoadName(c.m_Edge);if(!string.IsNullOrEmpty(n)&&n!=RoadName(except))return n;}
    return null;
   }
   result[1]=Toward(edge.m_End,road);result[2]=Toward(edge.m_Start,road);
   return result;
  }

  // Pedestrian crossings (marked or not) inside a junction.
  int Crossings(Entity node)
  {
   int n=0;
   if(EntityManager.HasBuffer<Game.Net.SubLane>(node))
    foreach(var sub in EntityManager.GetBuffer<Game.Net.SubLane>(node,true))
     if(EntityManager.HasComponent<PedestrianLane>(sub.m_SubLane)&&(EntityManager.GetComponentData<PedestrianLane>(sub.m_SubLane).m_Flags&(PedestrianLaneFlags.Crosswalk|PedestrianLaneFlags.Unsafe))!=0)n++;
   return n;
  }

  readonly HashSet<Entity> closedNodes=new HashSet<Entity>();
  object JunctionInfo()
  {
   var r=Rules;r.CrossingNodes(closedNodes);
   var list=new List<object>();
   var set=new List<Entity>(r.NoCrossing);foreach(var node in r.QueueInside)if(!r.NoCrossing.Contains(node))set.Add(node);
   foreach(var node in set)if(EntityManager.Exists(node)&&EntityManager.HasComponent<Node>(node))list.Add(new{node.Index,node.Version,Name=PlaceName(node),Crossing=r.NoCrossing.Contains(node),Queue=r.QueueInside.Contains(node)});
   var selected=picker.SelectedNode;
   if(selected==Entity.Null||!EntityManager.Exists(selected))
    return new{Selected=false,HoverName=picker.HoveredNode!=Entity.Null&&EntityManager.Exists(picker.HoveredNode)?PlaceName(picker.HoveredNode):null,List=list};
   int roads=0;
   if(EntityManager.HasBuffer<ConnectedEdge>(selected))foreach(var c in EntityManager.GetBuffer<ConnectedEdge>(selected,true))if(RoadInspector.IsRoad(EntityManager,c.m_Edge))roads++;
   bool closed=r.NoCrossing.Contains(selected),auto=!closed&&closedNodes.Contains(selected);
   // Another place to cross nearby: a neighbouring node (one road away) with open crossings.
   bool alternative=false;
   if(EntityManager.HasBuffer<ConnectedEdge>(selected))
    foreach(var c in EntityManager.GetBuffer<ConnectedEdge>(selected,true))
    {
     if(!EntityManager.HasComponent<Edge>(c.m_Edge))continue;
     var e=EntityManager.GetComponentData<Edge>(c.m_Edge);
     var other=e.m_Start==selected?e.m_End:e.m_Start;
     if(other!=selected&&!closedNodes.Contains(other)&&Crossings(other)>0){alternative=true;break;}
    }
   int straight=r.StraightLanes(selected,null,out bool signal);
   return new{Selected=true,selected.Index,selected.Version,Name=PlaceName(selected),Roads=roads,Crossings=Crossings(selected),Closed=closed,Auto=auto,Warn=closed&&!alternative,
    Queue=r.QueueInside.Contains(selected),StraightLanes=straight,QueueSignal=signal,List=list};
  }

  void DrawJunctionOverlay()
  {
   var buffer=World.GetOrCreateSystemManaged<Game.Rendering.OverlayRenderSystem>().GetBuffer(out var writer);
   writer.Complete();
   Rules.CrossingNodes(closedNodes);
   var red=new UnityEngine.Color32(255,110,96,230);
   foreach(var node in closedNodes)
    if(EntityManager.Exists(node)&&EntityManager.HasComponent<Node>(node))
     buffer.DrawCircle(red,new UnityEngine.Color32(255,110,96,40),.9f,0,new float2(0,1),EntityManager.GetComponentData<Node>(node).m_Position,22f);
   void Ring(Entity node,UnityEngine.Color32 color,float size)
   {
    if(node==Entity.Null||!EntityManager.Exists(node)||!EntityManager.HasComponent<Node>(node))return;
    buffer.DrawCircle(color,new UnityEngine.Color32(color.r,color.g,color.b,30),1.1f,0,new float2(0,1),EntityManager.GetComponentData<Node>(node).m_Position,size);
   }
   var cyan=new UnityEngine.Color32(34,211,238,230);
   foreach(var node in Rules.QueueInside)
    if(EntityManager.Exists(node)&&EntityManager.HasComponent<Node>(node))
     buffer.DrawCircle(cyan,new UnityEngine.Color32(34,211,238,30),.9f,0,new float2(0,1),EntityManager.GetComponentData<Node>(node).m_Position,closedNodes.Contains(node)?18f:22f);
   Ring(picker.HoveredNode,new UnityEngine.Color32(255,255,255,150),26f);
   Ring(picker.SelectedNode,UiTheme.Accent((byte)240),28f);
  }

  // Map layer of the rule being edited on the 车道规则 page (the lane-change white lines are drawn elsewhere).
  void DrawLaneRuleOverlay(Game.Rendering.OverlayRenderSystem.Buffer buffer)
  {
   var r=Rules;
   void Road(Entity road,UnityEngine.Color32 color,float width)
   {
    if(!RoadInspector.IsRoad(EntityManager,road)||!EntityManager.HasComponent<EdgeGeometry>(road))return;
    var g=EntityManager.GetComponentData<EdgeGeometry>(road);
    buffer.DrawCurve(color,g.m_Start.m_Left,width);buffer.DrawCurve(color,g.m_End.m_Left,width);
    buffer.DrawCurve(color,g.m_Start.m_Right,width);buffer.DrawCurve(color,g.m_End.m_Right,width);
   }
   switch(laneTab)
   {
    case "speed":foreach(var road in r.Speed.Keys)Road(road,new UnityEngine.Color32(120,190,255,200),1.2f);break;

    case "yellow":
     foreach(var road in r.DoubleYellow)
      if(RoadInspector.IsRoad(EntityManager,road)&&EntityManager.HasComponent<Curve>(road))
       buffer.DrawCurve(new UnityEngine.Color32(240,190,60,230),EntityManager.GetComponentData<Curve>(road).m_Bezier,1.4f);
     break;
    case "truck":
     foreach(var pair in r.LaneBans)
      for(byte d=1;d<=2;d++)
      {
       var groups=r.LaneGroups(pair.Key,d);
       for(int i=0;i<groups.Count;i++)
        if(r.Banned(pair.Key,d,i)!=0)foreach(var lane in groups[i])buffer.DrawCurve(new UnityEngine.Color32(255,190,90,190),EntityManager.GetComponentData<Curve>(lane).m_Bezier,1.6f);
      }
     break;
   }
  }
 }
}
