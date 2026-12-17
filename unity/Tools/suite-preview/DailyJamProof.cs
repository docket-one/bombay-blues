
using System;
using CardboardXR.ButtonBeat;
static class DailyJamProof {
 static void Require(bool ok,string why) { if(!ok)throw new Exception(why); }
 public static void Main(){
   var day=new DateTime(2026,12,16);
   var a=RhythmRound.DailyJam(day);
   var b=RhythmRound.DailyJam(day.AddHours(19));
   var c=RhythmRound.DailyJam(day.AddDays(1));
   Require(a.Notes.Length==256 && a.Duration>=120 && a.Duration<124,"must be a two-minute set");
   bool changed=false;
   for(int i=0;i<a.Notes.Length;i++) {
     Require(a.Notes[i].At==b.Notes[i].At && a.Notes[i].Lane==b.Notes[i].Lane,"same date must replay");
     Require(a.Notes[i].Lane>=0 && a.Notes[i].Lane<3 && (i==0 || a.Notes[i].At>a.Notes[i-1].At),"playable note data");
     changed |= a.Notes[i].Lane!=c.Notes[i].Lane;
     Require(a.Press(a.Notes[i].At,a.Notes[i].Lane)==Judgment.Perfect,"each lane must be playable");
   }
   Require(changed && a.Finished && a.Hits==256 && a.Misses==0,"daily variation and finish");
   Require(new RhythmRound(2026,false).Notes.Length==36 && new RhythmRound(2026,true).Notes.Length==72,"classic modes intact");
   Console.WriteLine("PASS: 256-note Daily Jam; local-date repeatability, variation, full scoring, and unchanged classics.");
 }
}
