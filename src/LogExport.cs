using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace RoadLaneLock
{
 // Settings → Diagnostics → Export logs: the mod's logs plus the game's Modding.log (which mods loaded) in one
 // zip on the desktop, with the player's Windows user folder replaced by <user>. Texture dumps and Player.log
 // stay out (large, and Player.log carries more of the machine than a bug report needs).
 internal static class LogExport
 {
  static readonly string[] Files={"RoadLaneLock.log","RoadLaneLock-events.jsonl","RoadLaneLock-events.1.jsonl","RoadLaneLock-diag.json","RoadLaneLock-topology.json","Modding.log"};

  internal static string Export()
  {
   try
   {
    var folder=Diagnostics.Folder;
    var target=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    if(string.IsNullOrEmpty(target)||!Directory.Exists(target))target=folder;
    var path=Path.Combine(target,"TrafficToolbox-logs-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".zip");
    var included=new StringBuilder();
    using(var stream=File.Create(path))
    using(var zip=new ZipArchive(stream,ZipArchiveMode.Create))
    {
     foreach(var name in Files)
     {
      var file=Path.Combine(folder,name);
      if(!File.Exists(file))continue;
      string text;
      // The game keeps its logs open for writing.
      using(var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
      using(var reader=new StreamReader(input,Encoding.UTF8))text=reader.ReadToEnd();
      Write(zip,name,Scrub(text));
      included.Append("  ").Append(name).Append('\n');
     }
     Write(zip,"info.txt",Info(included.ToString()));
    }
    Mod.Log.Info("日志已导出："+Scrub(path));
    try{System.Diagnostics.Process.Start("explorer.exe","/select,\""+path+"\"");}catch(Exception){}
    return path;
   }
   catch(Exception ex){Mod.Log.Warn("导出日志失败："+ex.Message);return null;}
  }

  static void Write(ZipArchive zip,string name,string text)
  {
   using(var writer=new StreamWriter(zip.CreateEntry(name,CompressionLevel.Optimal).Open(),new UTF8Encoding(false)))writer.Write(text);
  }

  static string Info(string included)
  {
   var s=Mod.Settings;
   return "Traffic Toolbox "+Mod.Version+"\n"+
    "Game "+UnityEngine.Application.version+" ("+UnityEngine.SystemInfo.operatingSystem+")\n"+
    "Exported "+DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"\n\n"+
    "Tested game build: "+Mod.SupportedGame+"\n"+
    "Game API compatible: "+Mod.ApiCompatible+(string.IsNullOrEmpty(Mod.ApiProblem)?"":" (missing: "+Mod.ApiProblem+")")+"\n"+
    "Rules running: "+Mod.RulesAllowed+"\n"+
    "Pause after game update: "+(s!=null&&s.PauseOnGameUpdate)+"\n"+
    "Diagnostic logging: "+Diagnostics.On+"\n\n"+
    "Files:\n"+included+
    (Diagnostics.On?"":"\nDiagnostic logging was off: turn it on in the mod settings, reproduce the problem, then export again for the full event log.\n");
  }

  // The Windows user folder (and so the user name) out of every path, with \ or / and any letter case.
  static string Scrub(string text)
  {
   var profile=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
   if(string.IsNullOrEmpty(profile))return text;
   var pattern=Regex.Escape(profile.TrimEnd('\\','/')).Replace(@"\\",@"[\\/]{1,2}");
   return Regex.Replace(text,pattern,"<user>",RegexOptions.IgnoreCase);
  }
 }
}
