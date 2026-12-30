using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Windows.Forms;

namespace TVHotkeys {
    internal static class Games {
        internal const string Hash = "AD0B60084999EAC14CF68D5BB17EEFEB33629E167984C9DE02030C091285B3D4";
        internal const string Sdl = "F3DA36B11207813C14FD8C290DFDB9172CF5FA7F350E4F8FCD15E5D687525023";
        internal const string MainPak = "278AAFC3077A72AC0DD5D8818B797040FC518DC08E59584314C16FB939F2958F";
        static readonly object HashLock=new object();
        static readonly System.Collections.Generic.Dictionary<string,Tuple<long,long,bool>> Cache=new System.Collections.Generic.Dictionary<string,Tuple<long,long,bool>>(StringComparer.OrdinalIgnoreCase);
        internal static bool Same(string a, string b) {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }
        internal static bool Local(string path) {
            if (string.IsNullOrEmpty(path) || !Path.IsPathRooted(path) || path.StartsWith(@"\\")) return false;
            var drive = new DriveInfo(Path.GetPathRoot(path));
            return drive.DriveType == DriveType.Fixed || drive.DriveType == DriveType.Removable;
        }
        internal static bool Matches(string path, string expected) {
            lock(HashLock) {
                var info=new FileInfo(path);
                if(!info.Exists) return false;
                long length=info.Length,ticks=info.LastWriteTimeUtc.Ticks;
                Tuple<long,long,bool> cached;
                if(Cache.TryGetValue(path,out cached) && cached.Item1==length && cached.Item2==ticks) return cached.Item3;
                bool valid;
                if((Same(expected,Hash) && length!=7525376) ||
                   (Same(expected,Sdl) && length!=2491904) ||
                   (Same(expected,MainPak) && length!=136815307)) {
                    Cache[path]=Tuple.Create(length,ticks,false);
                    return false;
                }
                using (var stream = File.OpenRead(path))
                using (var sha = SHA256.Create())
                    valid=BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "") == expected;
                info.Refresh();
                if(!info.Exists || info.Length!=length || info.LastWriteTimeUtc.Ticks!=ticks) return false;
                Cache[path]=Tuple.Create(length,ticks,valid);
                return valid;
            }
        }
        internal static bool Valid(string path) {
            try {
                if (!Local(path) || !Same(Path.GetFileName(path), "Lawn.exe")) return false;
                var dir = Path.GetDirectoryName(path);
                string dll = Path.Combine(dir, "SDL3.dll");
                return File.Exists(path) && new FileInfo(path).Length == 7525376 &&
                    File.Exists(Path.Combine(dir, @"assets\setup.env")) &&
                    File.Exists(Path.Combine(dir, @"assets\main.pak")) &&
                    Matches(Path.Combine(dir,@"assets\main.pak"),MainPak) &&
                    File.Exists(Path.Combine(dir, "SDL3_net.dll")) && File.Exists(dll) &&
                    Matches(path, Hash) && Matches(dll, Sdl);
            } catch (Exception) { return false; }
        }
        internal static string ProcessFile(Process process) {
            try { return process.MainModule.FileName; } catch (Exception) { return null; }
        }
        internal static List<string> Find(string saved) {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var paths = new List<string>();
            Action<string> add = p => { if (!string.IsNullOrEmpty(p) && seen.Add(p) && Valid(p)) paths.Add(p); };
            foreach (var p in Process.GetProcessesByName("Lawn"))
                using (p) add(ProcessFile(p));
            add(saved);
            var folder = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            for (int i=0; folder != null && i<3; i++,folder=folder.Parent)
                add(Path.Combine(folder.FullName, "Lawn.exe"));
            foreach (var root in new [] {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads"),
                Path.Combine(Settings.Home,"Programs")
            }) {
                try {
                    if (!Local(root) || !Directory.Exists(root)) continue;
                    add(Path.Combine(root,"Lawn.exe"));
                    foreach (var d in new DirectoryInfo(root).EnumerateDirectories().Take(160)) {
                        if ((d.Attributes & FileAttributes.ReparsePoint) == 0)
                            add(Path.Combine(d.FullName,"Lawn.exe"));
                    }
                } catch (IOException) {} catch (UnauthorizedAccessException) {}
            }
            return paths;
        }
    }

    [DataContract]
    internal sealed class Settings {
        internal static readonly string Home = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        internal static readonly string Dir = Path.Combine(Home, "PvZTVHotkeys");
        static readonly string FileName = Path.Combine(Dir,"config.json");
        [DataMember] public string Game=null;
        [DataMember] public bool Zombie=false;
        [DataMember] public bool Keypad=false;
        [DataMember] public int[] PlantPoints, ZombiePoints;
        internal int[] Points {
            get { return Zombie ? ZombiePoints : PlantPoints; }
            set { if (Zombie) ZombiePoints=value; else PlantPoints=value; }
        }
        internal static Settings Load() {
            try {
                if (new FileInfo(FileName).Length < 16384)
                    using (var f=File.OpenRead(FileName))
                        return (Settings)new DataContractJsonSerializer(typeof(Settings)).ReadObject(f) ?? new Settings();
            } catch (Exception) {}
            return new Settings();
        }
        internal bool Save() {
            try {
                Directory.CreateDirectory(Dir);
                var temp=FileName+"."+Guid.NewGuid().ToString("N")+".tmp";
                using (var f=File.Open(temp,FileMode.CreateNew,FileAccess.Write))
                    new DataContractJsonSerializer(typeof(Settings)).WriteObject(f,this);
                if (File.Exists(FileName)) File.Replace(temp,FileName,null);
                else File.Move(temp,FileName);
                return true;
            } catch (Exception) { return false; }
        }
    }

    internal struct Layout {
        public double X,Y,Sx,Sy;
        internal Layout(double x,double y,double sx,double sy) { X=x;Y=y;Sx=sx;Sy=sy; }
        internal Point At(double x,double y) {
            return new Point((int)Math.Round(X+x*Sx), (int)Math.Round(Y+y*Sy));
        }
        internal Point Slot(bool zombie,int index) {
            return At((zombie?686:303)+59*index,102);
        }
        internal static IEnumerable<Layout> Options(Size size) {
            double w=size.Width/1280.0,h=size.Height/720.0,fit=Math.Min(w,h);
            yield return new Layout((size.Width-1280*fit)/2,(size.Height-720*fit)/2,fit,fit);
            if (Math.Abs(w-h)>0.002) {
                yield return new Layout(0,0,w,h);
                if (w<h) yield return new Layout((size.Width-1280*h)/2,0,h,h);
            }
        }
        internal static bool Brown(Color c) {
            return c.R>=83 && c.R<=247 && c.G>=32 && c.G<=137 && c.B<=82 &&
                c.R>1.52*c.G && c.G>1.36*c.B;
        }
        internal static bool Purple(Color c) {
            return c.R>=65 && c.R<=185 && Math.Abs(c.R-c.G)<=13 && c.B-c.G>=19 && c.B-c.G<=62;
        }
        bool Near(Bitmap bit, Point p, bool purple) {
            for(int dy=-1;dy<=1;dy++) for(int dx=-1;dx<=1;dx++) {
                int x=p.X+dx,y=p.Y+dy;
                if(x<0 || y<0 || x>=bit.Width || y>=bit.Height) continue;
                var c=bit.GetPixel(x,y);
                if(purple ? Purple(c) : Brown(c)) return true;
            }
            return false;
        }
        internal bool Visible(Bitmap bit) {
            int left=0,right=0,rowsA=0,rowsB=0;
            foreach(int y in new[]{78,96,113,134}) {
                if(Near(bit,At(201,y),false)) left++;
                if(Near(bit,At(1088,y),true)) right++;
            }
            if(left<3 || right<3) return false;
            for(int i=0;i<6;i++) {
                int a=303+59*i,b=686+59*i;
                if(Near(bit,At(a,64),false) && Near(bit,At(a,140),false)) rowsA++;
                if(Near(bit,At(b,64),true) && Near(bit,At(b,140),true)) rowsB++;
            }
            return rowsA>=3 && rowsB>=3;
        }
        internal bool Calibrated(int[] pts,bool zombie,Size size) {
            if(pts==null || pts.Length!=6 || pts[0]!=size.Width || pts[1]!=size.Height) return false;
            var p=Slot(zombie,0);
            var q=Slot(zombie,5);
            return Math.Abs((double)pts[2]-p.X)<=Sx*23 && Math.Abs((double)pts[3]-p.Y)<=Sy*29 &&
                Math.Abs((double)pts[4]-q.X)<=Sx*23 && Math.Abs((double)pts[5]-q.Y)<=Sy*29 &&
                Math.Abs((double)pts[3]-pts[5])<=Sy*20;
        }
        internal Point Target(int index, Settings cfg,Size size) {
            if(index<0 || index>5) throw new ArgumentOutOfRangeException("index");
            var a=cfg.Points;
            if(!Calibrated(a,cfg.Zombie,size)) return Slot(cfg.Zombie,index);
            return new Point((int)Math.Round(a[2]+(a[4]-a[2])*index/5.0),
                             (int)Math.Round(a[3]+(a[5]-a[3])*index/5.0));
        }
        internal static bool Detect(Bitmap bit,Size size,out Layout map) {
            foreach(var candidate in Options(size)) {
                if(candidate.Visible(bit)) { map=candidate; return true; }
            }
            map=new Layout();
            return false;
        }
    }

    internal static class Win {
        [StructLayout(LayoutKind.Sequential)] struct Rect { public int left,top,right,bottom; }
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h,out Rect rect);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h,ref Point point);
        [DllImport("user32.dll")] internal static extern IntPtr WindowFromPoint(Point p);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int code);
        [DllImport("user32.dll",SetLastError=true)] static extern bool PostMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
        internal static bool Down(Keys key) { return GetAsyncKeyState((int)key)<0; }
        internal static bool Busy() {
            return Down(Keys.ControlKey) || Down(Keys.ShiftKey) || Down(Keys.Menu) ||
                Down(Keys.LWin) || Down(Keys.RWin) || Down(Keys.LButton) || Down(Keys.RButton) || Down(Keys.MButton);
        }
        internal static bool Bounds(IntPtr h,out Rectangle bounds) {
            Rect r;
            var p=Point.Empty;
            bounds=Rectangle.Empty;
            if(!GetClientRect(h,out r) || !ClientToScreen(h,ref p) ||
               r.right<600 || r.bottom<330 || r.right>16384 || r.bottom>8192) return false;
            bounds = new Rectangle(p.X,p.Y,r.right,r.bottom);
            return true;
        }
        internal static bool ReadHud(Rectangle b,out Layout layout) {
            int height=0;
            foreach(var m in Layout.Options(b.Size)) height=Math.Max(height,m.At(0,146).Y+2);
            using (var bit=new Bitmap(b.Width,height))
            using (var g=Graphics.FromImage(bit)) {
                g.CopyFromScreen(b.Location,Point.Empty,bit.Size);
                return Layout.Detect(bit,b.Size,out layout);
            }
        }
        static IntPtr Coord(Point p) { return (IntPtr)((p.Y<<16)|p.X); }
        internal static bool SendSlot(IntPtr h,Point card,Point original) {
            var a=Coord(card);
            var z=IntPtr.Zero;
            if (!PostMessage(h,0x200,z,a)) return false;
            bool down=PostMessage(h,0x201,(IntPtr)1,a);
            bool up=!down || PostMessage(h,0x202,z,a) || PostMessage(h,0x202,z,a);
            return PostMessage(h,0x200,z,Coord(original)) && down && up;
        }
        internal static bool Select(IntPtr h, int pid, Rectangle b,Point card) {
            int now;
            Rectangle current;
            Point p=Cursor.Position;
            var absolute=new Point(b.Left+card.X,b.Top+card.Y);
            if(!b.Contains(p) || !b.Contains(absolute) || WindowFromPoint(absolute)!=h ||
               WindowFromPoint(p)!=h || Busy() || !Bounds(h,out current) || current!=b ||
               GetWindowThreadProcessId(h,out now)==0 || now!=pid || h!=GetForegroundWindow()) return false;
            return SendSlot(h,card,new Point(p.X-b.X,p.Y-b.Y));
        }
    }
}
