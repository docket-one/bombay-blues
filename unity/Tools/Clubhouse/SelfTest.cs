using System;
using CardboardXR.Clubhouse;
class Tests {
 static void Eq(bool b){if(!b)throw new Exception("fixture failed");}
 static void Main(){
 var a=new TableRound(42,false);var b=new TableRound(42,false);
 Eq(a.Length==6);for(int i=0;i<6;i++)Eq(a.At(i)==b.At(i));
 var x=new TableRound(42,true); Eq(x.Length==9);
 for(int i=0;i<x.Length;i++){Eq(x.At(i)>=0&&x.At(i)<4);if(i!=0)Eq(x.At(i)!=x.At(i-1));}
 for(int i=0;i<a.Length;i++)Eq(a.Submit(a.At(i)));
 Eq(a.Finished&&a.Score==6&&!a.Submit(0));
 Eq(!b.Submit(-1)&&b.Progress==0);
 Eq(!b.Submit((b.At(0)+1)%4)&&b.Finished&&b.Score==0);
 var q=new QuizRound(42);int mask=0;
 while(!q.Finished){Eq((mask&(1<<q.CurrentId))==0);mask|=1<<q.CurrentId;Eq(q.Answer(q.Correct));}
 Eq(q.Score==5&&!q.Answer(0));
 Console.WriteLine("Clubhouse deterministic rotation, scoring and stops passed");
 }
}
