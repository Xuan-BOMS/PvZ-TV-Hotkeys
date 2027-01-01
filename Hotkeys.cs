using System;
using System.Windows.Forms;

namespace TVHotkeys {
    static class Bindings {
        internal const int Side=7, Pause=8, Count=9;
        internal static int[] Defaults() {
            return new[]{49,50,51,52,53,54,55,(int)Keys.F7,(int)Keys.F8};
        }
        internal static string Title(int action) {
            return action==Side?"切换阵营":action==Pause?"暂停 / 恢复":"卡槽 "+(action+1);
        }
        internal static bool Allowed(Keys data) {
            var k=data & Keys.KeyCode;
            if(k<Keys.Back || k>Keys.OemClear || !Enum.IsDefined(typeof(Keys),k) ||
               (data & ~(Keys.KeyCode|Keys.Control|Keys.Alt|Keys.Shift))!=0) return false;
            switch(k) {
                case Keys.ControlKey: case Keys.ShiftKey: case Keys.Menu:
                case Keys.LShiftKey: case Keys.RShiftKey: case Keys.LControlKey: case Keys.RControlKey:
                case Keys.LMenu: case Keys.RMenu: case Keys.LWin: case Keys.RWin:
                case Keys.ProcessKey: case Keys.Packet: case Keys.Sleep: return false;
            }
            bool alt=(data&Keys.Alt)!=0,ctrl=(data&Keys.Control)!=0;
            return !(alt && (k==Keys.F4 || k==Keys.Tab || k==Keys.Escape || k==Keys.Space)) &&
                   !(ctrl && k==Keys.Escape) && !(ctrl && alt && k==Keys.Delete);
        }
        internal static bool Valid(int[] keys) {
            if(keys==null || keys.Length!=Count) return false;
            for(int i=0;i<Count;i++)
                if(!Allowed((Keys)keys[i]) || Array.IndexOf(keys,keys[i])!=i) return false;
            return true;
        }
        internal static int Match(int[] keys,bool keypad,Keys data) {
            int index=Array.IndexOf(keys,(int)data);
            if(index<0 && keypad && data>=Keys.NumPad1 && data<=Keys.NumPad7)
                return (int)data-(int)Keys.NumPad1;
            return index;
        }
        internal static string Name(int data) {
            var value=(Keys)data;
            return ((value&Keys.Control)!=0?"Ctrl+":"")+((value&Keys.Alt)!=0?"Alt+":"")+
                   ((value&Keys.Shift)!=0?"Shift+":"")+KeyName(value&Keys.KeyCode);
        }
        static string KeyName(Keys k) {
            if(k>=Keys.D0 && k<=Keys.D9) return ((int)k-(int)Keys.D0).ToString();
            if(k>=Keys.NumPad0 && k<=Keys.NumPad9) return "Num "+((int)k-(int)Keys.NumPad0);
            switch(k) {
                case Keys.Space:return "空格";
                case Keys.Return:return "Enter";
                case Keys.Escape:return "Esc";
                case Keys.Back:return "退格";
                case Keys.Delete:return "Del";
                case Keys.Insert:return "Ins";
                case Keys.Capital:return "大写锁定";
                case Keys.Prior:return "PgUp";
                case Keys.Next:return "PgDn";
                case Keys.Left:return "←";
                case Keys.Right:return "→";
                case Keys.Down:return "↓";
                case Keys.Up:return "↑";
                case Keys.Oem1:return ";";
                case Keys.Oem2:return "/";
                case Keys.Oem3:return "`";
                case Keys.Oem4:return "[";
                case Keys.Oem5:return "\\";
                case Keys.Oem6:return "]";
                case Keys.Oem7:return "'";
                case Keys.Oemcomma:return ",";
                case Keys.OemPeriod:return ".";
                case Keys.OemMinus:return "-";
                case Keys.Oemplus:return "=";
                case Keys.Add:return "Num +";
                case Keys.Subtract:return "Num -";
                case Keys.Multiply:return "Num *";
                case Keys.Divide:return "Num /";
                case Keys.Decimal:return "Num .";
            }
            string name=k.ToString();
            return name.Length<=8?name:"VK "+(int)k;
        }
    }
}
