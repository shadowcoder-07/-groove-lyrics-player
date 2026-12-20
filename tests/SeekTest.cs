// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: 2026 shadowcoder-07 and Groove Desktop contributors
using System;
using System.Reflection;
using System.Windows.Forms;
class SeekTest {
    static void Main() {
        var t=Assembly.LoadFrom("Groove.exe").GetType("Groove");
        var form=Activator.CreateInstance(t);
        var flags=BindingFlags.NonPublic|BindingFlags.Instance;
        t.GetField("duration",flags).SetValue(form,200.0);
        t.GetField("compact",flags).SetValue(form,false);
        var seek=t.GetMethod("SeekAt",flags);
        Func<int,double> at=x=>(double)seek.Invoke(form,new object[]{x});
        if(Math.Abs(at(65))>0.001 || Math.Abs(at(611)-200)>0.001 ||
           Math.Abs(at(338)-100)>0.001 || at(-100)!=0 || at(900)!=200)
            throw new Exception("Seek mapping failed");
        t.GetField("compact",flags).SetValue(form,true);
        if(Math.Abs(at(17))>0.001 || Math.Abs(at(283)-200)>0.001)
            throw new Exception("Compact seek mapping failed");
        var tray=(NotifyIcon)t.GetField("tray",flags).GetValue(form);
        tray.Visible=false; tray.Dispose(); ((Form)form).Dispose();
        Console.WriteLine("Seek mapping and boundary tests passed.");
    }
}
