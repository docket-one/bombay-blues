using System;
using BombayBlues.Experiences;
static class ModelTests
{
 static int count;
 static void Check(bool condition,string cue){count++;if(!condition)throw new Exception(cue);}
 static int Main()
 {
  foreach(bool hasRain in new[]{false,true})
  {
   var scene=new ScenicQuietState(hasRain,3);
   Check(scene.GuideIndex==-1&&scene.Gain>0&&scene.Gain<1,"optional guide, soft arrival");
   float gain=scene.Gain, rain=scene.RainLevel;
   Check(hasRain==(rain>0),"rain motion only in monsoon");
   scene.TogglePause();
   Check(scene.Gain==0&&scene.RainLevel==rain&&scene.GuideIndex==-1,"pause silences, and holds the drops where they hang");
   scene.TogglePause();
   Check(scene.Gain==gain&&scene.RainLevel==rain,"resume restores settings");
   scene.CycleSound(); Check(scene.Gain>gain,"raise sound intentionally");
   scene.CycleSound(); Check(scene.Gain==0,"mute");
   scene.CycleSound(); Check(scene.Gain==gain,"restore soft volume");
   if(hasRain){Check(scene.CycleRain()&&scene.RainLevel>rain,"optional heavier rain");Check(scene.CycleRain()&&scene.RainLevel==0,"disable rain");}
   else{Check(!scene.CycleRain()&&scene.RainLevel==0,"cannot invent rain outside monsoon");}
   for(int i=0;i<3;i++){scene.StepGuide();Check(scene.GuideIndex==i,"one advance per explicit select");}
   scene.StepGuide();Check(scene.GuideIndex==-1,"done leaves clean view");
   scene.StepGuide();scene.CloseGuide();Check(scene.GuideIndex==-1,"guide may be dismissed");
  }
  Console.WriteLine($"PASS: {count} Scenic Escape control assertions");
  return 0;
 }
}
