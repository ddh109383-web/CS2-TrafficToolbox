using Colossal.Serialization.Entities;
using Game;
using Game.Simulation;
using Unity.Entities;
namespace RoadLaneLock
{
 // Starts and stops the lane lock (LaneHookSystem), which runs just before the game's own car
 // navigation. This mod never switches the game's navigation on or off: it only reads whether it is
 // running, and pauses the lane lock when another mod has switched it off.
 public partial class RuntimeCoordinator:GameSystemBase
 {
  private RoadLaneLockNavigationSystem store;
  private CarNavigationSystem original;
  private LaneHookSystem hook;
  public bool HookActive {get;private set;}
  public bool RulesActive=>HookActive;
  public string Problem {get;private set;}="";
  public RoadLaneLockNavigationSystem Executor=>store;
  public RoadLaneLockNavigationSystem Store=>store;
  protected override void OnCreate()
  {
   base.OnCreate();
   store=World.GetOrCreateSystemManaged<RoadLaneLockNavigationSystem>();
   original=World.GetOrCreateSystemManaged<CarNavigationSystem>();
   hook=World.GetOrCreateSystemManaged<LaneHookSystem>();hook.Enabled=false;
  }
  public bool EnsureActive()
  {
   if(!Mod.ApiCompatible){Stop();Problem=L.T("游戏接口与本模组不兼容，全部规则已暂停，规则照常保存。");return false;}
   if(Mod.Settings!=null&&Mod.Settings.PauseOnGameUpdate&&!Mod.SupportedGame){Stop();Problem=L.T("游戏已更新，全部规则按设置暂停，规则照常保存。");return false;}
   if(!original.Enabled){Stop();Problem=L.T("原版车辆导航已被其他模组关闭，车道规则无法挂接。");return false;}
   if(!HookActive){hook.Enabled=true;HookActive=true;Mod.Log.Info("RoadLaneLock lane lock started.");Diagnostics.Event("laneHookStarted");}
   Problem="";return true;
  }
  void Stop()
  {
   if(!HookActive)return;
   hook.Enabled=false;HookActive=false;Mod.Log.Info("RoadLaneLock lane lock stopped.");
  }
  // Saving a rule works whether or not the lane lock can run right now.
  public void SetRule(Entity road,byte direction,bool enabled){store.SetRule(road,direction,enabled);EnsureActive();}
  protected override void OnUpdate(){EnsureActive();}
  protected override void OnGameLoadingComplete(Purpose purpose,GameMode mode)
  {
   base.OnGameLoadingComplete(purpose,mode);
   if(mode==GameMode.Game)EnsureActive();
  }
  public void Release(){Stop();}
  // Clears every lane-change rule; jam relief and lane bans stay. Vehicles the lane lock still holds
  // finish their move and are handed back to the game's pathfinding by the lane lock itself.
  public void ResetAll(){store.ClearLaneRules();Mod.Log.Info("Lane change rules cleared.");}
 }
}
