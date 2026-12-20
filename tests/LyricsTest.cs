// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: 2026 shadowcoder-07 and Groove Desktop contributors
using System;
using System.Collections;
using System.Reflection;
class LyricsTest {
    static void Main() {
        var t=Assembly.LoadFrom("Groove.exe").GetType("Groove");
        var parse=t.GetMethod("ParseTimedLyrics",BindingFlags.Static|BindingFlags.NonPublic);
        var lines=(IList)parse.Invoke(null,new object[]{"[00:12.50]Second\n[00:02.25][00:04.00]First\n[ar:Artist]"});
        if(lines.Count!=3) throw new Exception("Timestamp count failed");
        double first=(double)lines[0].GetType().GetField("Time").GetValue(lines[0]);
        string words=(string)lines[0].GetType().GetField("Text").GetValue(lines[0]);
        if(Math.Abs(first-2.25)>0.001 || words!="First") throw new Exception("Timestamp ordering failed");
        Console.WriteLine("Timed lyric parsing and ordering passed.");
    }
}
