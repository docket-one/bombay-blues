using System;
using CardboardXR.ButtonBeat;
class Tests {
 static void Eq(bool b){if(!b)throw new Exception("test failed");}
 static void Main(){
  var a=new RhythmRound(7,false); var b=new RhythmRound(7,false);
  Eq(a.Notes.Length==36); Eq(new RhythmRound(7,true).Notes.Length==72);
  for(int i=0;i<a.Notes.Length;i++) Eq(a.Notes[i].Lane==b.Notes[i].Lane && a.Notes[i].At==b.Notes[i].At);
  var n=a.Notes[0]; Eq(a.Press(n.At-.4,n.Lane)==Judgment.None); Eq(a.Press(n.At,n.Lane)==Judgment.Perfect); Eq(a.Score==100); Eq(a.Press(n.At,n.Lane)==Judgment.None);
  n=a.Notes[1]; Eq(a.Press(n.At,(n.Lane+1)%3)==Judgment.Miss); Eq(a.Combo==0);
  a.Advance(a.Duration+1); Eq(a.Finished && a.Hits==1 && a.Misses==35); Eq(a.Press(a.Duration+1,0)==Judgment.None);
  var c=new RhythmRound(3,true); n=c.Notes[0]; Eq(c.Press(n.At+.08,n.Lane)==Judgment.Good);
  Console.WriteLine("Button Beat deterministic fixture passed");
 }
}
