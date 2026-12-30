using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TVHotkeys.Setup {
    static partial class SetupApp {
        internal static readonly string Product="PvZ TV 快捷键";
        static readonly string AppName="PvZTVHotkeys.exe";
        static readonly string Id=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\PvZTVHotkeys";
        internal static readonly string Home=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        internal static readonly string Default=Path.Combine(Home,"Programs","PvZTVHotkeys");
        internal static readonly string Menu=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"PvZ TV Hotkeys");
        internal static readonly string Link=Path.Combine(Menu,Product+".lnk");
        internal static bool Same(string a,string b) {return string.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
        [STAThread] static int Main(string[] args) {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try {
                if(args.Length>0 && string.Equals(args[0],"/uninstall",StringComparison.OrdinalIgnoreCase))
                    return Uninstall();
                if(args.Length==2 && Same(args[0],"/remove")) return CompleteRemoval(args[1]);
                Application.Run(new InstallForm());
                return 0;
            } catch(Exception ex) {
                MessageBox.Show("操作没有完成。\r\n"+ex.Message,Product,MessageBoxButtons.OK,MessageBoxIcon.Error);
                return 1;
            }
        }
        internal static byte[] Payload() {
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("PvZTVHotkeys.exe"))
                if(stream==null) throw new InvalidDataException("找不到快捷键助手程序。");
                else {
                    using(var output=new MemoryStream()) {
                        stream.CopyTo(output);
                        byte[] bytes=output.ToArray();
                        using(var sha=SHA256.Create())
                            if(BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","")!=AppHash)
                                throw new InvalidDataException("安装文件完整性校验失败。");
                        return bytes;
                    }
                }
        }
        internal static bool Local(string path) {
            try {
                if(string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path) ||
                   path.StartsWith(@"\\") || string.Equals(Path.GetFullPath(path),Path.GetPathRoot(path),StringComparison.OrdinalIgnoreCase))
                    return false;
                return new DriveInfo(Path.GetPathRoot(path)).DriveType==DriveType.Fixed ||
                    new DriveInfo(Path.GetPathRoot(path)).DriveType==DriveType.Removable;
            } catch(Exception) { return false; }
        }
        internal static bool Allowed(string folder) {
            if(!Local(folder)) return false;
            var d=new DirectoryInfo(Path.GetFullPath(folder));
            if(!d.FullName.StartsWith(Path.GetFullPath(Home)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)) return false;
            while(d!=null && !Same(d.FullName,Home)) {
                if(d.Exists && (d.Attributes & FileAttributes.ReparsePoint)!=0) return false;
                d=d.Parent;
            }
            return d!=null;
        }
        internal static string Registered() {
            using(var key=Registry.CurrentUser.OpenSubKey(Id)) {
                var folder=key==null?null:key.GetValue("InstallLocation") as string;
                if(key!=null && !Allowed(folder)) throw new IOException("安装记录中的路径无效。");
                return folder;
            }
        }
        internal static void Shortcut(string directory,string name,string target,string args,string work) {
            Type shellType=Type.GetTypeFromProgID("WScript.Shell");
            if(shellType==null) throw new InvalidOperationException("无法创建开始菜单快捷方式。");
            object shell=Activator.CreateInstance(shellType);
            try {
                object link=shellType.InvokeMember("CreateShortcut",BindingFlags.InvokeMethod,null,shell,new object[]{Path.Combine(directory,name+".lnk")});
                var type=link.GetType();
                type.InvokeMember("TargetPath",BindingFlags.SetProperty,null,link,new object[]{target});
                type.InvokeMember("Arguments",BindingFlags.SetProperty,null,link,new object[]{args});
                type.InvokeMember("WorkingDirectory",BindingFlags.SetProperty,null,link,new object[]{work});
                type.InvokeMember("Description",BindingFlags.SetProperty,null,link,new object[]{Product});
                type.InvokeMember("Save",BindingFlags.InvokeMethod,null,link,null);
                Marshal.FinalReleaseComObject(link);
            } finally { Marshal.FinalReleaseComObject(shell); }
        }
        internal static void Register(string folder,string uninstall) {
            using(var key=Registry.CurrentUser.CreateSubKey(Id)) {
                key.SetValue("DisplayName",Product,RegistryValueKind.String);
                key.SetValue("DisplayVersion","0.2.0",RegistryValueKind.String);
                key.SetValue("DisplayIcon",Path.Combine(folder,AppName),RegistryValueKind.String);
                key.SetValue("Publisher","PvZ TV Hotkeys",RegistryValueKind.String);
                key.SetValue("InstallLocation",folder,RegistryValueKind.String);
                key.SetValue("UninstallString","\""+uninstall+"\" /uninstall",RegistryValueKind.String);
                key.SetValue("NoModify",1,RegistryValueKind.DWord);
                key.SetValue("NoRepair",1,RegistryValueKind.DWord);
            }
        }
        internal static bool Running(string app) { return RunningAt(Path.GetFileNameWithoutExtension(app),app); }
        static int Uninstall() {
            string folder=Registered();
            if(folder==null || !Same(Application.ExecutablePath,Path.Combine(folder,"unins000.exe")))
                throw new IOException("请从 Windows 已安装的应用中卸载。");
            if(MessageBox.Show("卸载 PvZ TV 快捷键？个人设置会保留。",Product,
                MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.OK) return 0;
            string temp;
            using(Remove(folder,out temp)) return 0;
        }
        internal static Process Remove(string folder,out string temp) {
            if(!Same(folder,Registered())) throw new IOException("未找到安装记录。");
            if(Running(Path.Combine(folder,AppName))) throw new IOException("请先退出快捷键助手。");
            string source=Path.Combine(folder,"unins000.exe");
            temp=Path.Combine(Path.GetTempPath(),"PvZTVHotkeys-remove-"+Guid.NewGuid().ToString("N")+".exe");
            File.Copy(source,temp,false);
            try {
                return Process.Start(new ProcessStartInfo {
                    FileName=temp,Arguments="/remove \""+folder+"\"",UseShellExecute=false,
                    CreateNoWindow=true,WorkingDirectory=Path.GetTempPath()
                });
            } catch { File.Delete(temp);throw; }
        }
        static int CompleteRemoval(string folder) {
            string temp=Application.ExecutablePath;
            string app=Path.Combine(folder,AppName), uninstall=Path.Combine(folder,"unins000.exe");
            if(!Same(folder,Registered()) ||
               !Same(Path.GetDirectoryName(temp),Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar)) ||
               !Path.GetFileName(temp).StartsWith("PvZTVHotkeys-remove-",StringComparison.OrdinalIgnoreCase) ||
               !File.Exists(uninstall) || !File.ReadAllBytes(uninstall).SequenceEqual(File.ReadAllBytes(temp))) return 2;
            try {
                for(int i=0;i<100 && Running(uninstall);i++) Thread.Sleep(100);
                if(Running(app) || Running(uninstall)) throw new IOException("请退出快捷键助手后重试。");
                if(File.Exists(Link)) File.Delete(Link);
                if(Directory.Exists(Menu) && !Directory.EnumerateFileSystemEntries(Menu).Any()) Directory.Delete(Menu);
                File.Delete(app);
                File.Delete(uninstall);
                Registry.CurrentUser.DeleteSubKey(Id,false);
                if(Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
                return 0;
            } finally {ScheduleDelete(temp);}
        }
        static void ScheduleDelete(string path) {
            const string script="Wait-Process -Id $env:PVZ_REMOVER_PID -ErrorAction SilentlyContinue; "+
                "Remove-Item -LiteralPath $env:PVZ_REMOVER_FILE -ErrorAction SilentlyContinue";
            var info=new ProcessStartInfo {
                FileName=Path.Combine(Environment.SystemDirectory,"WindowsPowerShell","v1.0","powershell.exe"),
                Arguments="-NoProfile -NonInteractive -Command \""+script+"\"",
                UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetTempPath()
            };
            info.EnvironmentVariables["PVZ_REMOVER_FILE"]=path;
            info.EnvironmentVariables["PVZ_REMOVER_PID"]=Process.GetCurrentProcess().Id.ToString();
            using(Process.Start(info)) {}
        }
        static bool RunningAt(string name,string path) {
            foreach(var p in Process.GetProcessesByName(name)) using(p) try {
                if(string.Equals(Path.GetFullPath(p.MainModule.FileName),Path.GetFullPath(path),StringComparison.OrdinalIgnoreCase)) return true;
            } catch(Exception) {}
            return false;
        }
    }
    sealed class InstallForm:Form {
        readonly ActionButton install=new ActionButton("安装",Face.Primary);
        readonly ActionButton browse=new ActionButton("更改",Face.Default);
        readonly ActionButton folder=new ActionButton("",Face.Path);
        readonly ActionButton launch=new ActionButton("安装完成后打开助手",Face.Tick) {Selected=true};
        readonly ToolTip tip=new ToolTip();
        bool busy;
        internal InstallForm() {
            Text="安装 "+SetupApp.Product;
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            FormBorderStyle=FormBorderStyle.FixedDialog;
            MaximizeBox=MinimizeBox=false;
            StartPosition=FormStartPosition.CenterScreen;
            BackColor=Color.White;
            ForeColor=Theme.Ink;
            AutoScaleMode=AutoScaleMode.None;
            float scale;
            using(var g=CreateGraphics()) scale=g.DpiX/96f;
            Func<int,int> px=x=>(int)Math.Round(x*scale);
            ClientSize=new Size(px(500),px(260));
            Font=new Font("Microsoft YaHei UI",14*scale,GraphicsUnit.Pixel);
            Paint+=(s,e)=>Theme.Mark(e.Graphics,px(26),px(23),px(39));
            var title=new Label {Text=Text,Font=new Font(Font.FontFamily,20*scale,FontStyle.Bold,GraphicsUnit.Pixel),AutoSize=true};
            var label=new Label {Text="当前用户的安装位置",ForeColor=Theme.Sub,AutoSize=true};
            title.Location=new Point(px(76),px(28));
            label.Location=new Point(px(26),px(85));
            folder.SetBounds(px(26),px(116),px(358),px(41));
            browse.SetBounds(px(392),px(116),px(82),px(41));
            launch.SetBounds(px(26),px(190),px(230),px(42));
            install.SetBounds(px(302),px(190),px(172),px(42));
            foreach(var b in new[]{folder,browse,install,launch}) b.Unit=scale;
            Controls.AddRange(new Control[]{title,label,folder,browse,launch,install});
            string previous=SetupApp.Registered();
            folder.Text=previous??SetupApp.Default;
            tip.SetToolTip(folder,folder.Text);
            if(previous!=null) {
                install.Text="更新";
                browse.Visible=false;
                folder.Width=px(448);
                folder.Cursor=Cursors.Default;
            } else {
                browse.Click+=(s,e)=>Choose();
                folder.Click+=(s,e)=>Choose();
            }
            AcceptButton=install;
            launch.Click+=(s,e)=>{launch.Selected=!launch.Selected;launch.Invalidate();};
            install.Click+=async(s,e)=>await Install();
            FormClosing+=(s,e)=>e.Cancel=busy;
            Disposed+=(s,e)=>tip.Dispose();
        }
        void Choose() {
            using(var dialog=new FolderBrowserDialog {Description="选择当前用户 LocalAppData 内的文件夹",SelectedPath=SetupApp.Home}) {
                if(dialog.ShowDialog(this)!=DialogResult.OK) return;
                if(!SetupApp.Allowed(dialog.SelectedPath)) {
                    MessageBox.Show(this,"请在当前用户的 LocalAppData 下选择独立文件夹。",Text);
                    return;
                }
                folder.Text=dialog.SelectedPath;
                tip.SetToolTip(folder,folder.Text);
            }
        }
        async System.Threading.Tasks.Task Install() {
            if(busy) return;
            busy=true;
            Enabled=false;
            string path=folder.Text;
            try {
                string source=Application.ExecutablePath;
                await System.Threading.Tasks.Task.Run(()=>Commit(path,source));
            } catch(Exception ex) {
                MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);
                return;
            } finally {busy=false;Enabled=true;}
            if(launch.Selected) {
                try {Process.Start(new ProcessStartInfo {FileName=Path.Combine(path,"PvZTVHotkeys.exe"),WorkingDirectory=path});}
                catch(Exception) {MessageBox.Show(this,"安装完成，请从开始菜单打开助手。",Text);}
            }
            Close();
        }
        internal static void Commit(string path,string source) {
            if(!SetupApp.Allowed(path)) throw new IOException("安装路径无效。");
            string previous=SetupApp.Registered();
            string app=Path.Combine(path,"PvZTVHotkeys.exe");
            if(previous!=null && !SetupApp.Same(previous,path)) throw new IOException("请先卸载旧版本。");
            if(SetupApp.Running(app)) throw new IOException("请先退出快捷键助手。");
            if(previous==null && (File.Exists(app) || File.Exists(Path.Combine(path,"unins000.exe")) || File.Exists(SetupApp.Link)))
                throw new IOException("目标位置存在同名文件，请选择其他文件夹。");
            byte[] bytes=SetupApp.Payload();
            Directory.CreateDirectory(path);
            string temp=Path.Combine(path,"PvZTVHotkeys.exe."+Guid.NewGuid().ToString("N")+".tmp");
            string backup=app+"."+Guid.NewGuid().ToString("N")+".previous";
            string uninstaller=Path.Combine(path,"unins000.exe");
            string installerTemp=uninstaller+"."+Guid.NewGuid().ToString("N")+".tmp";
            string uninstallBackup=uninstaller+"."+Guid.NewGuid().ToString("N")+".previous";
            string menu=SetupApp.Menu;
            Directory.CreateDirectory(menu);
            bool appMoved=false,installedNew=false,uninstallerMoved=false,uninstallerNew=false,registered=false,link=false;
            bool oldApp=File.Exists(app),oldUninstaller=File.Exists(uninstaller);
            try {
                File.WriteAllBytes(temp,bytes);
                using(var sha=SHA256.Create()) if(BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(temp))).Replace("-","")!=SetupApp.AppHash) throw new InvalidDataException("安装文件写入校验失败。");
                File.Copy(source,installerTemp,false);
                if(oldApp) {File.Move(app,backup);appMoved=true;}
                File.Move(temp,app);installedNew=true;
                if(oldUninstaller) {File.Move(uninstaller,uninstallBackup);uninstallerMoved=true;}
                File.Move(installerTemp,uninstaller);uninstallerNew=true;
                SetupApp.Shortcut(menu,"PvZ TV 快捷键",app,"",path);link=true;
                SetupApp.Register(path,uninstaller);registered=true;
            } catch {
                if(link && previous==null) {try{File.Delete(SetupApp.Link);}catch{}}
                if(installedNew) {try{File.Delete(app);}catch{}}
                if(appMoved && File.Exists(backup)) File.Move(backup,app);
                if(uninstallerNew) {try{File.Delete(uninstaller);}catch{}}
                if(uninstallerMoved && File.Exists(uninstallBackup)) File.Move(uninstallBackup,uninstaller);
                throw;
            } finally {
                if(registered && appMoved) {try{if(File.Exists(backup))File.Delete(backup);}catch{}}
                if(registered && uninstallerMoved) {try{if(File.Exists(uninstallBackup))File.Delete(uninstallBackup);}catch{}}
                try{if(File.Exists(temp))File.Delete(temp);}catch{}
                try{if(File.Exists(installerTemp))File.Delete(installerTemp);}catch{}
            }
        }
    }

}
