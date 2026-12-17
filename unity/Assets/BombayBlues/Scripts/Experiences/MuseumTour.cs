using System;

namespace BombayBlues.Experiences
{
    public sealed class MuseumTour
    {
        public sealed class Question
        {
            public readonly string Prompt;
            public readonly string[] Choices;
            public readonly int Correct;
            public Question(string prompt,int correct,params string[] choices) { Prompt=prompt; Correct=correct; Choices=choices; }
        }
        public sealed class Exhibit
        {
            public readonly string Short, Title, Detail;
            public readonly Question[] Questions;
            public Exhibit(string name,string title,string detail,params Question[] questions)
            { Short=name; Title=title; Detail=detail; Questions=questions; }
        }
        public static readonly Exhibit[] Exhibits =
        {
            new Exhibit("Apollo 11","The Eagle lands",
                "July 1969. Eagle carried Neil Armstrong and Buzz Aldrin to the Moon. Michael Collins remained in lunar orbit in Columbia.",
                new Question("Which spacecraft landed on the Moon?",1,"Columbia","Eagle","Webb"),
                new Question("Who remained in lunar orbit?",2,"Armstrong","Aldrin","Collins")),
            new Exhibit("Webb","A golden eye",
                "Webb studies infrared light. Its primary mirror uses 18 hexagonal segments, and its sunshield keeps the telescope cold.",
                new Question("What kind of light does Webb study?",0,"Infrared","Radio","Gamma rays"),
                new Question("What keeps Webb cold?",2,"An engine","Moon rocks","Sunshield")),
            new Exhibit("Perseverance","A geologist on Mars",
                "Perseverance explores Jezero Crater for signs of ancient microbial life. It collects and caches rock samples.",
                new Question("Where is the rover exploring?",2,"Lunar orbit","The Sun","Jezero Crater"),
                new Question("What does Perseverance cache?",1,"Moon dust","Rock samples","Star images"))
        };
        readonly bool[] stamps=new bool[Exhibits.Length];
        public int Selected { get; private set; }
        public int Round { get; private set; }
        public int CompletedCount { get; private set; }
        public Question CurrentQuestion => Exhibits[Selected].Questions[Round % Exhibits[Selected].Questions.Length];
        public bool Completed(int exhibit) => exhibit>=0 && exhibit<stamps.Length && stamps[exhibit];
        public void Open(int exhibit)
        {
            if(exhibit<0 || exhibit>=Exhibits.Length) throw new ArgumentOutOfRangeException(nameof(exhibit));
            Selected=exhibit;
        }
        public bool Answer(int choice)
        {
            if(Completed(Selected) || choice!=CurrentQuestion.Correct) return false;
            stamps[Selected]=true;
            CompletedCount++;
            return true;
        }
        public void Reset() { Round=(Round+1)%2; CompletedCount=0; Array.Clear(stamps,0,stamps.Length); }
    }
}
