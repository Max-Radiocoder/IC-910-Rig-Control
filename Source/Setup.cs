using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Runtime.InteropServices;

[assembly:AssemblyTitle("IC-910 Rig Control PH Setup")]
[assembly:AssemblyDescription("Per-user or all-users installer for IC-910 Rig Control PH")]
[assembly:AssemblyProduct("IC-910 Rig Control PH")]
[assembly:AssemblyVersion("1.13.0.0")]
[assembly:AssemblyFileVersion("1.13.0.0")]

static class Setup {
  const string Product="IC-910 Rig Control PH", Version="1.13-PH", App="IC910RigControl.exe", Maint="Maintenance.exe", Notes="README.txt", Marker=".ic910-owner";
  const string Owner="IC910RigControl-PH-per-user-v1";
  const string RegKey=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\IC910RigControl-PH";
  const string Folder="IC910RigControl-PH";
  static string Root(bool all){return all?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Folder):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs",Folder);}
  static string ScopeName(bool all){return Product+(all?" (All users)":"");}
  static string Menu(bool all){return Path.Combine(Environment.GetFolderPath(all?Environment.SpecialFolder.CommonPrograms:Environment.SpecialFolder.Programs),ScopeName(all)+".lnk");}
  static string Desktop(bool all){return Path.Combine(Environment.GetFolderPath(all?Environment.SpecialFolder.CommonDesktopDirectory:Environment.SpecialFolder.DesktopDirectory),ScopeName(all)+".lnk");}
  static RegistryKey Hive(bool all){return all?Registry.LocalMachine:Registry.CurrentUser;}
  static string MarkerValue(bool all){return all?Owner+"-all-users":Owner;}
  static bool IsAdmin(){using(var id=WindowsIdentity.GetCurrent())return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);}
  static void RequireAdmin(bool all){if(all&&!IsAdmin())throw new UnauthorizedAccessException("Administrator approval is required for an all-users installation.");}
  static Process StartElevated(string args){return Process.Start(new ProcessStartInfo(Application.ExecutablePath,args){UseShellExecute=true,Verb="runas",WorkingDirectory=Path.GetDirectoryName(Application.ExecutablePath)});}
  [DllImport("kernel32.dll",SetLastError=true,CharSet=CharSet.Unicode)] static extern bool MoveFileEx(string existing,string replacement,int flags);
  static string Quote(string s){return "\""+s+"\"";}
  static bool Same(string a,string b){return String.Equals(Path.GetFullPath(a),Path.GetFullPath(b),StringComparison.OrdinalIgnoreCase);}
  static bool Owned(string root,bool all=false){return File.Exists(Path.Combine(root,Marker))&&File.ReadAllText(Path.Combine(root,Marker))==MarkerValue(all);}
  static void SafeDirectory(string root){
    if(Directory.Exists(root)&&(File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)throw new IOException("Installation directory is a link; refusing to modify it.");
  }
  static void SafeFile(string path){
    if(File.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Refusing to modify a linked file: "+path);
  }
  static byte[] Resource(string name){
    using(Stream input=Assembly.GetExecutingAssembly().GetManifestResourceStream(name)){
      if(input==null)throw new IOException("Embedded payload missing: "+name);
      using(var ms=new MemoryStream()){input.CopyTo(ms);return ms.ToArray();}
    }
  }
  static void Put(string path,byte[] data){
    SafeFile(path);string tmp=path+".new";SafeFile(tmp);
    try{File.WriteAllBytes(tmp,data);if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);}
    finally{if(File.Exists(tmp))File.Delete(tmp);}
  }
  static void InstallFiles(string root,bool all=false){
    SafeDirectory(root);Directory.CreateDirectory(root);SafeFile(Path.Combine(root,Marker));
    if(!Owned(root,all)){
      if(Directory.GetFileSystemEntries(root).Length!=0)throw new IOException("The destination is not an IC-910 Rig Control installation. No existing files were overwritten.");
      File.WriteAllText(Path.Combine(root,Marker),MarkerValue(all));
    }
    string exe=Path.Combine(root,App),maintenance=Path.Combine(root,Maint);
    if(File.Exists(exe)){SafeFile(exe);using(File.Open(exe,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){}}
    if(Same(Application.ExecutablePath,maintenance))throw new IOException("Run the downloaded setup to install or upgrade.");
    Put(exe,Resource("AppPayload"));
    Put(Path.Combine(root,Notes),Resource("ReadmePayload"));
    Put(maintenance,File.ReadAllBytes(Application.ExecutablePath));
  }
  static void Assert(bool check,string text,StringBuilder report){if(!check)throw new Exception("FAIL: "+text);report.AppendLine("PASS: "+text);}
  static string LinkTarget(string path){
    object shell=null,link=null;
    try{
      shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
      link=shell.GetType().InvokeMember("CreateShortcut",BindingFlags.InvokeMethod,null,shell,new object[]{path});
      return (string)link.GetType().InvokeMember("TargetPath",BindingFlags.GetProperty,null,link,null);
    } finally {if(link!=null)Marshal.FinalReleaseComObject(link);if(shell!=null)Marshal.FinalReleaseComObject(shell);}
  }
  static void Shortcut(string path,string exe){
    SafeFile(path);
    if(File.Exists(path)&&!Same(LinkTarget(path),exe))throw new IOException("A different shortcut already exists at "+path+". It was not overwritten.");
    Directory.CreateDirectory(Path.GetDirectoryName(path));object shell=null,link=null;
    try{
      shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
      link=shell.GetType().InvokeMember("CreateShortcut",BindingFlags.InvokeMethod,null,shell,new object[]{path});
      var type=link.GetType();
      type.InvokeMember("TargetPath",BindingFlags.SetProperty,null,link,new object[]{exe});
      type.InvokeMember("WorkingDirectory",BindingFlags.SetProperty,null,link,new object[]{Path.GetDirectoryName(exe)});
      type.InvokeMember("Description",BindingFlags.SetProperty,null,link,new object[]{Product+" "+Version});
      type.InvokeMember("Save",BindingFlags.InvokeMethod,null,link,null);
    } finally {if(link!=null)Marshal.FinalReleaseComObject(link);if(shell!=null)Marshal.FinalReleaseComObject(shell);}
  }
  static void RemoveShortcut(string path,string exe){SafeFile(path);if(File.Exists(path)&&Same(LinkTarget(path),exe))File.Delete(path);}
  static void Register(string root,bool all){
    using(var key=Hive(all).CreateSubKey(RegKey)){
      key.SetValue("DisplayName",ScopeName(all));
      key.SetValue("DisplayVersion",Version);
      key.SetValue("Publisher","IC-910 Rig Control");
      key.SetValue("DisplayIcon",Path.Combine(root,App));
      key.SetValue("InstallLocation",root);
      key.SetValue("UninstallString",Quote(Path.Combine(root,Maint))+(all?" --uninstall-all":" --uninstall"));
      key.SetValue("NoModify",1,RegistryValueKind.DWord);key.SetValue("NoRepair",1,RegistryValueKind.DWord);
      key.SetValue("EstimatedSize",(int)((new FileInfo(Path.Combine(root,App)).Length+new FileInfo(Path.Combine(root,Maint)).Length+1023)/1024),RegistryValueKind.DWord);
    }
  }
  static void RemoveFiles(string root,bool all=false){
    SafeDirectory(root);SafeFile(Path.Combine(root,Marker));if(!Owned(root,all))throw new IOException("Installation marker missing. No files removed.");
    foreach(string name in new[]{App,Maint,Notes,Marker})SafeFile(Path.Combine(root,name));
    string exe=Path.Combine(root,App);if(File.Exists(exe))using(File.Open(exe,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){}
    foreach(string name in new[]{App,Notes,Maint,Marker}){string path=Path.Combine(root,name);if(File.Exists(path))File.Delete(path);}
    if(Directory.Exists(root)&&Directory.GetFileSystemEntries(root).Length==0)Directory.Delete(root,false);
  }
  static void InstallScope(bool all,bool desktop){
    RequireAdmin(all);string root=Root(all),exe=Path.Combine(root,App);
    InstallFiles(root,all);Register(root,all);Shortcut(Menu(all),exe);
    if(desktop)Shortcut(Desktop(all),exe);else RemoveShortcut(Desktop(all),exe);
  }
  static void Uninstall(bool all){
    if(all&&!IsAdmin()){using(var elevated=StartElevated("--uninstall-all")){}return;}
    RequireAdmin(all);string root=Root(all);
    if(!Same(Application.ExecutablePath,Path.Combine(root,Maint)))throw new IOException("Use the installed maintenance program in Windows Installed apps.");
    if(MessageBox.Show("Remove "+Product+(all?" for all Windows users?":" from this Windows user?")+" Close the radio app before continuing.","Uninstall "+Product,MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
    SafeDirectory(root);SafeFile(Path.Combine(root,Marker));if(!Owned(root,all))throw new IOException("No recognized installation was found.");
    // A privileged uninstaller must not execute a helper in a standard-user
    // writable location. Program Files is trusted and has inherited ACLs.
    string helperDir=all?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Folder+"-Uninstall-"+Guid.NewGuid().ToString("N")):Path.Combine(Path.GetTempPath(),Folder+"-Uninstall-"+Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(helperDir);SafeDirectory(helperDir);
    string helper=Path.Combine(helperDir,"remove.exe");File.Copy(Application.ExecutablePath,helper,false);
    Process.Start(new ProcessStartInfo(helper,(all?"--remove-all ":"--remove ")+Process.GetCurrentProcess().Id){UseShellExecute=false,WorkingDirectory=helperDir,CreateNoWindow=true});
  }
  static void Remove(int parent,bool all){
    RequireAdmin(all);
    try{using(var p=Process.GetProcessById(parent)){if(!p.WaitForExit(15000))throw new IOException("Close the maintenance program and try again.");}}catch(ArgumentException){}
    string root=Root(all),exe=Path.Combine(root,App);
    RemoveFiles(root,all);RemoveShortcut(Menu(all),exe);RemoveShortcut(Desktop(all),exe);
    using(var k=Hive(all).OpenSubKey(RegKey)){
      if(k!=null&&!String.IsNullOrEmpty(Convert.ToString(k.GetValue("InstallLocation","")))&&Same(Convert.ToString(k.GetValue("InstallLocation","")),root)){
        k.Close();Hive(all).DeleteSubKey(RegKey,false);
      }
    }
    if(all){string helper=Application.ExecutablePath,dir=Path.GetDirectoryName(helper);
      // Schedule just this uniquely named helper for deletion on reboot.
      string parentDir=Path.GetDirectoryName(dir);
      if(Same(parentDir,Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles))&&Path.GetFileName(dir).StartsWith(Folder+"-Uninstall-",StringComparison.OrdinalIgnoreCase)&&Path.GetFileName(helper)=="remove.exe"){
        MoveFileEx(helper,null,4);MoveFileEx(dir,null,4);
      }
    }
    MessageBox.Show(ScopeName(all)+" has been uninstalled. Portable copies and unrelated files were not removed.","Uninstall complete",MessageBoxButtons.OK,MessageBoxIcon.Information);
  }
  static string Hash(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");}
  static int SelfTest(string root){
    Directory.CreateDirectory(root);string test=Path.Combine(root,"install"),reportPath=Path.Combine(root,"Installer-test-results.txt");var report=new StringBuilder();
    try{
      InstallFiles(test);Assert(Owned(test)&&File.Exists(Path.Combine(test,App))&&File.Exists(Path.Combine(test,Maint)),"embedded payload and maintenance executable installed",report);
      Assert(Hash(File.ReadAllBytes(Path.Combine(test,App)))==Hash(Resource("AppPayload")),"installed executable exactly matches embedded package",report);
      Assert(Hash(File.ReadAllBytes(Path.Combine(test,Notes)))==Hash(Resource("ReadmePayload")),"installed README exactly matches embedded package",report);
      string keep=Path.Combine(test,"unrelated.txt");File.WriteAllText(keep,"preserve");InstallFiles(test);
      Assert(File.Exists(keep)&&Hash(File.ReadAllBytes(Path.Combine(test,App)))==Hash(Resource("AppPayload")),"upgrade preserves unrelated file and refreshes app",report);
      string lnk=Path.Combine(root,"Test shortcut.lnk");Shortcut(lnk,Path.Combine(test,App));Assert(Same(LinkTarget(lnk),Path.Combine(test,App)),"Windows shortcut targets installed executable",report);
      RemoveShortcut(lnk,Path.Combine(test,App));Assert(!File.Exists(lnk),"matching shortcut removed",report);
      RemoveFiles(test);Assert(File.Exists(keep)&&!File.Exists(Path.Combine(test,App))&&!File.Exists(Path.Combine(test,Maint)),"uninstall removes only owned files and preserves unrelated file",report);
      bool blocked=false;try{InstallFiles(test);}catch(IOException){blocked=true;}Assert(blocked&&File.Exists(keep),"unowned nonempty destination protected",report);
      string machine=Path.Combine(root,"machine-install");InstallFiles(machine,true);
      Assert(Owned(machine,true)&&!Owned(machine)&&!Owned(test,true),"all-users marker is distinct from current-user ownership",report);
      Assert(!Same(Root(false),Root(true))&&Hive(false)==Registry.CurrentUser&&Hive(true)==Registry.LocalMachine,"scope selects distinct install folder and registry hive",report);
      Assert(!Same(Menu(false),Menu(true))&&!Same(Desktop(false),Desktop(true)),"scope selects distinct shortcut paths",report);
      bool wrongScope=false;try{RemoveFiles(machine,false);}catch(IOException){wrongScope=true;}
      Assert(wrongScope&&File.Exists(Path.Combine(machine,App)),"wrong-scope uninstall cannot remove machine payload",report);
      string machineLink=Path.Combine(root,"All users test.lnk");Shortcut(machineLink,Path.Combine(machine,App));RemoveShortcut(machineLink,Path.Combine(machine,App));
      Assert(!File.Exists(machineLink)&&Hash(File.ReadAllBytes(Path.Combine(machine,App)))==Hash(Resource("AppPayload")),"all-users payload and matching shortcut verified in isolation",report);
      RemoveFiles(machine,true);Assert(!Directory.Exists(machine),"all-users owned payload removed in isolation",report);
      report.AppendLine("All 14 installer checks passed. Actual registry, Program Files, UAC and desktops were not modified or exercised.");
      using(var form=new InstallerWindow()){form.Opacity=0;form.Show();Application.DoEvents();using(var bmp=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bmp,new Rectangle(0,0,form.Width,form.Height));bmp.Save(Path.Combine(root,"Setup-preview.png"));}form.Close();}
      File.WriteAllText(reportPath,report.ToString());return 0;
    }catch(Exception ex){report.AppendLine(ex.ToString());File.WriteAllText(reportPath,report.ToString());return 1;}
  }
  class InstallerWindow:Form{
    Button install,close;CheckBox desktop;Label status;RadioButton justMe,allUsers;TextBox target;bool installedAll;
    static readonly Color BG=Color.FromArgb(15,24,34), Ink=Color.FromArgb(234,244,250), Muted=Color.FromArgb(163,186,199), Accent=Color.FromArgb(78,221,187);
    Label LabelAt(string text,int x,int y,int w,int h,int size,Color c,bool bold=false){var l=new Label{Text=text,Location=new Point(x,y),Size=new Size(w,h),ForeColor=c,Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular)};Controls.Add(l);return l;}
    Button ButtonAt(string text,int x,int y,int w,bool primary){var b=new Button{Text=text,Location=new Point(x,y),Size=new Size(w,38),FlatStyle=FlatStyle.Flat,ForeColor=primary?BG:Ink,BackColor=primary?Accent:Color.FromArgb(42,58,72),UseVisualStyleBackColor=false,Font=new Font("Segoe UI Semibold",10)};b.FlatAppearance.BorderSize=0;Controls.Add(b);return b;}
    public InstallerWindow(){
      Text=Product+" Setup";ClientSize=new Size(630,415);FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;StartPosition=FormStartPosition.CenterScreen;BackColor=BG;ForeColor=Ink;Font=new Font("Segoe UI",10);AutoScaleMode=AutoScaleMode.Dpi;
      LabelAt(Product,27,18,580,42,24,Accent,true);
      LabelAt("Windows Setup  |  Version "+Version,30,62,560,26,11,Muted);
      LabelAt("Who should be able to use this app?",30,102,570,30,15,Ink,true);
      justMe=new RadioButton{Text="Just me",Checked=true,AutoSize=true,Location=new Point(30,138),ForeColor=Ink};
      allUsers=new RadioButton{Text="All users (administrator approval)",AutoSize=true,Location=new Point(30,168),ForeColor=Ink};
      Controls.Add(justMe);Controls.Add(allUsers);
      LabelAt("Installation folder",30,207,555,23,10,Muted);
      target=new TextBox{Location=new Point(30,231),Size=new Size(570,28),ReadOnly=true,BackColor=Color.FromArgb(29,43,55),ForeColor=Ink,BorderStyle=BorderStyle.FixedSingle};Controls.Add(target);
      desktop=new CheckBox{Text="Create a desktop shortcut",Checked=true,AutoSize=true,Location=new Point(30,275),ForeColor=Ink};Controls.Add(desktop);
      status=LabelAt("",30,309,570,46,10,Muted);
      install=ButtonAt("Install",390,361,102,true);close=ButtonAt("Cancel",502,361,98,false);AcceptButton=install;CancelButton=close;close.Click+=(a,b)=>Close();install.Click+=InstallClick;
      justMe.CheckedChanged+=(a,b)=>ScopeChanged();allUsers.CheckedChanged+=(a,b)=>ScopeChanged();ScopeChanged();
    }
    void ScopeChanged(){target.Text=Root(allUsers.Checked);status.Text=allUsers.Checked?"Installs to Program Files, with shared shortcuts. Windows will request administrator approval.":"Creates a Start Menu shortcut for you. No administrator rights required.";status.ForeColor=Muted;}
    void InstallClick(object sender,EventArgs e){
      if(install.Text=="Launch"){try{Process.Start(Path.Combine(Root(installedAll),App));Close();}catch(Exception ex){MessageBox.Show(ex.Message,"Launch failed");}return;}
      installedAll=allUsers.Checked;install.Enabled=false;close.Enabled=false;desktop.Enabled=false;justMe.Enabled=false;allUsers.Enabled=false;
      try{
        if(installedAll&&!IsAdmin()){
          using(var child=StartElevated("--install-all "+(desktop.Checked?"1":"0"))){if(child==null)throw new IOException("Installation process did not start.");child.WaitForExit();if(child.ExitCode!=0)throw new IOException("All-users installation did not complete. Check the administrator prompt.");}
        }else InstallScope(installedAll,desktop.Checked);
        if(IsAdmin()){status.Text="Installation complete. Launch from Start Menu as your normal Windows user.";status.ForeColor=Accent;install.Visible=false;close.Text="Close";}else{status.Text="Installation complete. Choose Launch to open the app, or Close.";status.ForeColor=Accent;install.Text="Launch";close.Text="Close";}
      }catch(Exception ex){status.Text="Installation did not complete. Close existing copies and retry, or choose Just me.";status.ForeColor=Color.Salmon;MessageBox.Show(ex.Message,"Installation incomplete",MessageBoxButtons.OK,MessageBoxIcon.Error);desktop.Enabled=true;justMe.Enabled=true;allUsers.Enabled=true;}
      finally{install.Enabled=true;close.Enabled=true;}
    }
  }
  [STAThread]static int Main(string[] args){
    Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
    try{
      if(args.Length==2&&args[0]=="--self-test")return SelfTest(args[1]);
      if(args.Length==2&&args[0]=="--install-all"&&(args[1]=="0"||args[1]=="1")){InstallScope(true,args[1]=="1");return 0;}
      if(args.Length==1&&args[0]=="--uninstall"){Uninstall(false);return 0;}
      if(args.Length==1&&args[0]=="--uninstall-all"){Uninstall(true);return 0;}
      if(args.Length==2&&args[0]=="--remove"){Remove(int.Parse(args[1]),false);return 0;}
      if(args.Length==2&&args[0]=="--remove-all"){Remove(int.Parse(args[1]),true);return 0;}
      Application.Run(new InstallerWindow());return 0;
    }catch(Exception ex){MessageBox.Show(ex.Message,"IC-910 Setup",MessageBoxButtons.OK,MessageBoxIcon.Error);return 1;}
  }
}



