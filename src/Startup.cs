// SPDX-License-Identifier: MIT
using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class Groove {
    static string StartupLink {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),"Groove Desktop (Spotify).lnk"); }
    }
    static bool StartupEnabled() { return File.Exists(StartupLink); }
    void ToggleStartup() {
        try {
            if(StartupEnabled()) {
                File.Delete(StartupLink);
                return;
            }
            Type shellType=Type.GetTypeFromProgID("WScript.Shell",true);
            object shell=Activator.CreateInstance(shellType);
            object shortcut=null;
            try {
                shortcut=shellType.InvokeMember("CreateShortcut",BindingFlags.InvokeMethod,null,shell,new object[]{StartupLink});
                Type type=shortcut.GetType();
                string exe=Assembly.GetExecutingAssembly().Location;
                type.InvokeMember("TargetPath",BindingFlags.SetProperty,null,shortcut,new object[]{exe});
                type.InvokeMember("WorkingDirectory",BindingFlags.SetProperty,null,shortcut,new object[]{Path.GetDirectoryName(exe)});
                type.InvokeMember("Save",BindingFlags.InvokeMethod,null,shortcut,null);
            } finally {
                if(shortcut!=null && Marshal.IsComObject(shortcut)) Marshal.FinalReleaseComObject(shortcut);
                if(shell!=null && Marshal.IsComObject(shell)) Marshal.FinalReleaseComObject(shell);
            }
        } catch(Exception ex) {
            MessageBox.Show(this,"Could not update startup: "+ex.GetBaseException().Message,"Groove");
        }
    }
}
