using System.Collections.Generic;
using Colossal;
using Colossal.IO.AssetDatabase;
using Game.Modding;
using Game.Settings;

namespace RoadLaneLock
{
 [FileLocation("ModsSettings/RoadLaneLock/RoadLaneLock")]
 public sealed class Setting:ModSetting
 {
  public const string Section="Main",AppearanceGroup="Appearance",Group="LaneControl",TransitGroup="Transit",ParkingGroup="Parking",LanguageGroup="Language",DiagnosticsGroup="Diagnostics";
  public Setting(IMod mod):base(mod){}
  // G56: panel colours. Off = violet candy scheme; on = the game's own dark blue-grey look (easier with HDR).
  // Also switched from the panel header.
  [SettingsUISection(Section,AppearanceGroup)]
  public bool VanillaTheme{get;set;}
  // After a game update this build has not been checked against: pause the lane lock (off by default;
  // the rules stay saved either way).
  [SettingsUISection(Section,Group)]
  public bool PauseOnGameUpdate{get;set;}
  // Selecting a public transport vehicle or stop opens the transit page on its line.
  [SettingsUISection(Section,TransitGroup)]
  public bool AutoOpenTransit{get;set;}=true;
  // Opening a line in the transit page also switches the game's info panel to it.
  [SettingsUISection(Section,TransitGroup)]
  public bool SyncNativeLine{get;set;}=true;
  // Banning kerb parking also removes cars already parked there.
  [SettingsUISection(Section,ParkingGroup)]
  public bool ClearParkedOnBan{get;set;}=true;
  // Closing driveway lanes for the double yellow line also re-plans cars already routed through them.
  [SettingsUISection(Section,Group)]
  public bool DoubleYellowReroute{get;set;}=true;
  // Road paint text ("NO LANE CHANGE") on lane-locked lanes. Off keeps the solid divider lines only.
  [SettingsUISection(Section,Group)]
  public bool LaneChangeText{get;set;}=true;
  // Closing crossings for 禁止行人过街 also re-plans people already routed across them.
  [SettingsUISection(Section,Group)]
  public bool CrossingReroute{get;set;}=true;
  // Diagnostic files in the game Logs folder (snapshot, event log, texture dumps). Off by default.
  [SettingsUISection(Section,DiagnosticsGroup)]
  public bool DiagnosticLogging{get;set;}
  // One zip of the mod's logs on the desktop, for bug reports.
  [SettingsUIButton,SettingsUISection(Section,DiagnosticsGroup)]
  public bool ExportLogs{set{LogExport.Export();}}
  // Translation entry for players: export a template, open the folder where <locale>.json files go.
  [SettingsUIButton,SettingsUISection(Section,LanguageGroup)]
  public bool ExportTranslation{set{var path=L.ExportTemplate();if(path!=null){Mod.Log.Info("翻译模板已导出："+path);L.OpenFolder();}}}
  [SettingsUIButton,SettingsUISection(Section,LanguageGroup)]
  public bool OpenLanguageFolder{set{L.OpenFolder();L.Refresh(true);}}
  public override void SetDefaults(){PauseOnGameUpdate=false;AutoOpenTransit=true;SyncNativeLine=true;ClearParkedOnBan=true;DoubleYellowReroute=true;CrossingReroute=true;LaneChangeText=true;VanillaTheme=false;DiagnosticLogging=false;}
 }

 // Settings page text for one game language, from the same tables as the panel (source = Simplified Chinese).
 internal sealed class SettingLocale:IDictionarySource
 {
  readonly Setting setting;readonly string locale;
  public SettingLocale(Setting setting,string locale){this.setting=setting;this.locale=locale;}
  public IEnumerable<KeyValuePair<string,string>> ReadEntries(IList<IDictionaryEntryError> errors,Dictionary<string,int> indexCounts)
  {
   var table=L.IsSource(locale)?new Dictionary<string,string>():L.TableFor(locale);
   string T(string source)=>table.TryGetValue(source,out var text)&&!string.IsNullOrEmpty(text)?text:source;
   return new Dictionary<string,string>{
    {setting.GetSettingsLocaleID(),T("交通工具箱")},
    {setting.GetOptionTabLocaleID(Setting.Section),T("通用")},
    {setting.GetOptionGroupLocaleID(Setting.AppearanceGroup),T("外观")},
    {setting.GetOptionLabelLocaleID(nameof(Setting.VanillaTheme)),T("面板使用原版风格配色")},
    {setting.GetOptionDescLocaleID(nameof(Setting.VanillaTheme)),T("关闭时用紫色糖果配色；打开后用和原版界面一样的深蓝灰配色，开 HDR 时不刺眼。也可以在工具箱顶栏直接切换。")},
    {setting.GetOptionGroupLocaleID(Setting.Group),T("车道规则")},
    {setting.GetOptionGroupLocaleID(Setting.TransitGroup),T("公共交通信息")},
    {setting.GetOptionGroupLocaleID(Setting.ParkingGroup),T("路边停车")},
    {setting.GetOptionGroupLocaleID(Setting.LanguageGroup),T("语言")},
    {setting.GetOptionGroupLocaleID(Setting.DiagnosticsGroup),T("诊断")},
    {setting.GetOptionLabelLocaleID(nameof(Setting.DiagnosticLogging)),T("诊断日志")},
    {setting.GetOptionDescLocaleID(nameof(Setting.DiagnosticLogging)),T("把模组的状态快照、事件记录和贴图导出写到游戏 Logs 文件夹（RoadLaneLock-diag.json、RoadLaneLock-events.jsonl），供排查问题用。会定时写盘，平时请保持关闭。")},
    {setting.GetOptionLabelLocaleID(nameof(Setting.ExportLogs)),T("导出日志")},
    {setting.GetOptionDescLocaleID(nameof(Setting.ExportLogs)),T("把本模组的日志和游戏的模组加载记录打包成一个 zip 放到桌面，反馈问题时附上即可。路径里的 Windows 用户名会被替换掉。打开「诊断日志」后重现一次问题再导出，信息更完整。")},
    {setting.GetOptionLabelLocaleID(nameof(Setting.AutoOpenTransit)),T("点选公共交通车辆或站点时自动打开")},
    {setting.GetOptionDescLocaleID(nameof(Setting.AutoOpenTransit)),T("在游戏里点选公交、地铁等载客车辆或站点时，自动打开「公共交通信息」并定位到对应线路。")},
    {setting.GetOptionLabelLocaleID(nameof(Setting.SyncNativeLine)),T("交通面板选线路时同步原版面板")},
    {setting.GetOptionDescLocaleID(nameof(Setting.SyncNativeLine)),T("在「公共交通信息」里展开一条线路时，如果原版信息面板正开着这条线经过的车站或机场，就把它的「路线」切到这条线；原版正显示别的线路时，换成这条线。")},
    {setting.GetOptionLabelLocaleID(nameof(Setting.ClearParkedOnBan)),T("开启禁停时清走已停车辆")},
    {setting.GetOptionDescLocaleID(nameof(Setting.ClearParkedOnBan)),T("开启禁止路边停车后，把这段路边已经停着的车直接清走（和原版删除车辆一样）；读档后也会对已禁停路段清一次。")},
    {setting.GetOptionLabelLocaleID(nameof(Setting.DoubleYellowReroute)),T("双黄线封闭后让车辆改道")},
    {setting.GetOptionLabelLocaleID(nameof(Setting.CrossingReroute)),T("禁止过街后让行人改道")},
    {setting.GetOptionDescLocaleID(nameof(Setting.CrossingReroute)),T("路口新关闭人行横道时，已经规划好要从这里过马路的行人立即重新寻路，不再横穿。")},
    {setting.GetOptionDescLocaleID(nameof(Setting.DoubleYellowReroute)),T("双黄线新封住出入口车道时，已经规划好要走这些车道的车辆立即重新寻路，不再压线驶过。")},
    {setting.GetOptionLabelLocaleID(nameof(Setting.LaneChangeText)),T("路面显示禁止变道文字")},
    {setting.GetOptionDescLocaleID(nameof(Setting.LaneChangeText)),T("在禁止变道的车道上喷涂「禁止变道」字样。关掉后只保留车道间的实线，规则照常生效。")},
    {setting.GetOptionLabelLocaleID(nameof(Setting.PauseOnGameUpdate)),T("游戏更新后暂停全部规则")},
    {setting.GetOptionDescLocaleID(nameof(Setting.PauseOnGameUpdate)),T("游戏更新到本模组还没验证过的版本时，暂停本模组的全部规则（禁止变道、拥堵疏导、限速、限行、双黄线、禁止过街、禁停），等模组更新后再恢复。规则会照常保存，不会丢。默认关闭：游戏更新后照常运行。")},
    {setting.GetOptionLabelLocaleID(nameof(Setting.ExportTranslation)),T("导出翻译模板")},
    {setting.GetOptionDescLocaleID(nameof(Setting.ExportTranslation)),T("把全部界面文字和英文原文写到语言文件夹的 template.json，照着翻译后另存为「语言代码.json」（如 ja-JP.json）即可。")},
    {setting.GetOptionLabelLocaleID(nameof(Setting.OpenLanguageFolder)),T("打开语言文件夹")},
    {setting.GetOptionDescLocaleID(nameof(Setting.OpenLanguageFolder)),T("放在这里的「语言代码.json」会覆盖或补充内置文字；没翻译的条目显示英文。")},
   };
  }
  public void Unload(){}
 }
}
