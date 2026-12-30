using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using TVHotkeys.Setup;

static class InstallProbe {
    [STAThread] static int Main(string[] args) {
        string folder=Path.Combine(SetupApp.Home,"Programs","PvZTVHotkeys-Test-"+Guid.NewGuid().ToString("N"));
        try {
            if(SetupApp.Registered()!=null || Directory.Exists(SetupApp.Menu) || Directory.Exists(folder))
                throw new IOException("Install test requires a profile with no existing installation or shortcut.");
            if(SetupApp.Allowed(@"\\example.invalid\test") || SetupApp.Allowed(SetupApp.Home))
                throw new IOException("Invalid folder accepted");
            for(int i=0;i<2;i++) {
                InstallForm.Commit(folder,args[0]);
                if(!File.ReadAllBytes(Path.Combine(folder,"PvZTVHotkeys.exe")).SequenceEqual(SetupApp.Payload()) ||
                   !File.ReadAllBytes(Path.Combine(folder,"unins000.exe")).SequenceEqual(File.ReadAllBytes(args[0])) ||
                   !File.Exists(SetupApp.Link) || !SetupApp.Same(SetupApp.Registered(),folder))
                    throw new IOException("Invalid installed files, shortcut or registration");
            }
            Console.WriteLine("Per-user install, update, shortcut and registration passed");
            string temp;
            using(var remover=SetupApp.Remove(folder,out temp)) {
                if(!remover.WaitForExit(20000) || remover.ExitCode!=0) throw new IOException("Uninstaller failed");
            }
            for(int i=0;i<150 && File.Exists(temp);i++) Thread.Sleep(100);
            if(Directory.Exists(folder) || SetupApp.Registered()!=null || File.Exists(SetupApp.Link) || File.Exists(temp))
                throw new IOException("Uninstall cleanup failed");
            Console.WriteLine("Uninstall and temporary file cleanup passed");
            return 0;
        } catch(Exception e) {Console.Error.WriteLine(e);return 1;}
    }
}
