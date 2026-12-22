using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Runtime.InteropServices;

[assembly:AssemblyTitle("IC-910 Rig Control Setup")]
[assembly:AssemblyDescription("Per-user installer for IC-910 Rig Control")]
[assembly:AssemblyProduct("IC-910 Rig Control")]
[assembly:AssemblyVersion("1.7.0.0")]
[assembly:AssemblyFileVersion("1.7.0.0")]

static class Setup {
  const string Product="IC-910 Rig Control", Version="1.7", App="IC910RigControl.exe", Maint="Maintenance.exe", Notes="README.txt", Marker=".ic910-owner";
  const string Owner="IC910RigControl-per-user-v1";
  const string RegKey=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\IC910RigControl";
  static string Root {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","IC910RigControl");}}
  static string Menu {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),Product+".lnk");}}
  static string Desktop {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Product+".lnk");}}
  static string Quote(string s){return "\""+s+"\"";}
  static bool Same(string a,string b){return String.Equals(Path.GetFullPath(a),Path.GetFullPath(b),StringComparison.OrdinalIgnoreCase);}
  static bool Owned(string root){return File.Exists(Path.Combine(root,Marker))&&File.ReadAllText(Path.Combine(root,Marker))==Owner;}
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
  static void InstallFiles(string root){
    SafeDirectory(root);Directory.CreateDirectory(root);SafeFile(Path.Combine(root,Marker));
    if(!Owned(root)){
      if(Directory.GetFileSystemEntries(root).Length!=0)throw new IOException("The destination is not an IC-910 Rig Control installation. No existing files were overwritten.");
      File.WriteAllText(Path.Combine(root,Marker),Owner);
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
  static void RemoveShortcut(string path,string exe){if(File.Exists(path)&&Same(LinkTarget(path),exe))File.Delete(path);}
  static void Register(string root){
    using(var key=Registry.CurrentUser.CreateSubKey(RegKey)){
      key.SetValue("DisplayName",Product);
      key.SetValue("DisplayVersion",Version);
      key.SetValue("Publisher","IC-910 Rig Control");
      key.SetValue("DisplayIcon",Path.Combine(root,App));
      key.SetValue("InstallLocation",root);
      key.SetValue("UninstallString",Quote(Path.Combine(root,Maint))+" --uninstall");
      key.SetValue("NoModify",1,RegistryValueKind.DWord);key.SetValue("NoRepair",1,RegistryValueKind.DWord);
      key.SetValue("EstimatedSize",(int)((new FileInfo(Path.Combine(root,App)).Length+new FileInfo(Path.Combine(root,Maint)).Length+1023)/1024),RegistryValueKind.DWord);
    }
  }
  static void RemoveFiles(string root){
    SafeDirectory(root);if(!Owned(root))throw new IOException("Installation marker missing. No files removed.");
    foreach(string name in new[]{App,Maint,Notes,Marker})SafeFile(Path.Combine(root,name));
    string exe=Path.Combine(root,App);if(File.Exists(exe))using(File.Open(exe,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){}
    foreach(string name in new[]{App,Notes,Maint,Marker}){string path=Path.Combine(root,name);if(File.Exists(path))File.Delete(path);}
    if(Directory.Exists(root)&&Directory.GetFileSystemEntries(root).Length==0)Directory.Delete(root,false);
  }
  static void Uninstall(){
    if(MessageBox.Show("Remove "+Product+" from this Windows user? Close the radio app before continuing.","Uninstall "+Product,MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
    if(!Owned(Root))throw new IOException("No recognized installation was found.");
    string temp=Path.Combine(Path.GetTempPath(),"IC910-Uninstall-"+Guid.NewGuid().ToString("N")+".exe");
    File.Copy(Application.ExecutablePath,temp);
    Process.Start(new ProcessStartInfo(temp,"--remove "+Process.GetCurrentProcess().Id){UseShellExecute=false});
  }
  static void Remove(int parent){
    try{using(var p=Process.GetProcessById(parent)){if(!p.WaitForExit(15000))throw new IOException("Close the maintenance program and try again.");}}catch(ArgumentException){}
    string root=Root,exe=Path.Combine(root,App);
    RemoveFiles(root);RemoveShortcut(Menu,exe);RemoveShortcut(Desktop,exe);
    using(var k=Registry.CurrentUser.OpenSubKey(RegKey)){
      if(k!=null&&Same(Convert.ToString(k.GetValue("InstallLocation","")),root)){
        k.Close();Registry.CurrentUser.DeleteSubKey(RegKey,false);
      }
    }
    MessageBox.Show(Product+" has been uninstalled. Portable copies and unrelated files were not removed.","Uninstall complete",MessageBoxButtons.OK,MessageBoxIcon.Information);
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
      report.AppendLine("All 8 installer checks passed. Actual user registry and desktop were not modified.");
      using(var form=new InstallerWindow()){form.Opacity=0;form.Show();Application.DoEvents();using(var bmp=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bmp,new Rectangle(0,0,form.Width,form.Height));bmp.Save(Path.Combine(root,"Setup-preview.png"));}form.Close();}
      File.WriteAllText(reportPath,report.ToString());return 0;
    }catch(Exception ex){report.AppendLine(ex.ToString());File.WriteAllText(reportPath,report.ToString());return 1;}
  }
  class InstallerWindow:Form{
    Button install,close;CheckBox desktop;Label status;
    static readonly Color BG=Color.FromArgb(15,24,34), Ink=Color.FromArgb(234,244,250), Muted=Color.FromArgb(163,186,199), Accent=Color.FromArgb(78,221,187);
    Label LabelAt(string text,int x,int y,int w,int h,int size,Color c,bool bold=false){var l=new Label{Text=text,Location=new Point(x,y),Size=new Size(w,h),ForeColor=c,Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular)};Controls.Add(l);return l;}
    Button ButtonAt(string text,int x,int y,int w,bool primary){var b=new Button{Text=text,Location=new Point(x,y),Size=new Size(w,38),FlatStyle=FlatStyle.Flat,ForeColor=primary?BG:Ink,BackColor=primary?Accent:Color.FromArgb(42,58,72),UseVisualStyleBackColor=false,Font=new Font("Segoe UI Semibold",10)};b.FlatAppearance.BorderSize=0;Controls.Add(b);return b;}
    public InstallerWindow(){
      Text=Product+" Setup";ClientSize=new Size(630,365);FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;StartPosition=FormStartPosition.CenterScreen;BackColor=BG;ForeColor=Ink;Font=new Font("Segoe UI",10);AutoScaleMode=AutoScaleMode.Dpi;
      LabelAt("IC-910 Rig Control",27,18,580,42,24,Accent,true);
      LabelAt("Windows Setup  |  Version "+Version,30,62,560,26,11,Muted);
      LabelAt("Install for the current Windows user",30,109,570,34,15,Ink,true);
      LabelAt("Installation folder",30,146,555,23,10,Muted);
      var target=new TextBox{Location=new Point(30,171),Size=new Size(570,28),Text=Root,ReadOnly=true,BackColor=Color.FromArgb(29,43,55),ForeColor=Ink,BorderStyle=BorderStyle.FixedSingle};Controls.Add(target);
      desktop=new CheckBox{Text="Create a desktop shortcut",Checked=true,AutoSize=true,Location=new Point(30,215),ForeColor=Ink};Controls.Add(desktop);
      status=LabelAt("A Start Menu shortcut will also be created. No administrator rights required.",30,250,570,55,10,Muted);
      install=ButtonAt("Install",390,309,102,true);close=ButtonAt("Cancel",502,309,98,false);AcceptButton=install;CancelButton=close;close.Click+=(a,b)=>Close();install.Click+=InstallClick;
    }
    void InstallClick(object sender,EventArgs e){
      if(install.Text=="Launch"){try{Process.Start(Path.Combine(Root,App));Close();}catch(Exception ex){MessageBox.Show(ex.Message,"Launch failed");}return;}
      install.Enabled=false;close.Enabled=false;desktop.Enabled=false;
      try{
        InstallFiles(Root);string exe=Path.Combine(Root,App);Register(Root);Shortcut(Setup.Menu,exe);if(desktop.Checked)Shortcut(Desktop,exe);else RemoveShortcut(Desktop,exe);
        status.Text="Installation complete. Choose Launch to open the app, or Close.";status.ForeColor=Accent;install.Text="Launch";close.Text="Close";
      }catch(Exception ex){status.Text="Installation did not complete. Close an existing copy of the app and retry.";status.ForeColor=Color.Salmon;MessageBox.Show(ex.Message,"Installation incomplete",MessageBoxButtons.OK,MessageBoxIcon.Error);desktop.Enabled=true;}
      finally{install.Enabled=true;close.Enabled=true;}
    }
  }
  [STAThread]static int Main(string[] args){
    Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
    try{
      if(args.Length==2&&args[0]=="--self-test")return SelfTest(args[1]);
      if(args.Length==1&&args[0]=="--uninstall"){Uninstall();return 0;}
      if(args.Length==2&&args[0]=="--remove"){Remove(int.Parse(args[1]));return 0;}
      Application.Run(new InstallerWindow());return 0;
    }catch(Exception ex){MessageBox.Show(ex.Message,"IC-910 Setup",MessageBoxButtons.OK,MessageBoxIcon.Error);return 1;}
  }
}
