using System;
using BombayBlues.Experiences;

static class MuseumTests
{
    public static void Main()
    {
        var tour = new MuseumTour();
        for (int round = 0; round < 2; round++)
        {
            for (int i = 0; i < MuseumTour.Exhibits.Length; i++)
            {
                tour.Open(i);
                int answer = tour.CurrentQuestion.Correct;
                if (answer < 0 || answer >= tour.CurrentQuestion.Choices.Length ||
                    tour.Answer(-1) || !tour.Answer(answer) || tour.Answer(answer) ||
                    tour.CompletedCount != i + 1)
                    throw new Exception("Incorrect exhibit scoring");
            }
            tour.Reset();
            if (tour.CompletedCount != 0 || tour.Round == round) throw new Exception("Replay failed");
        }
        Console.WriteLine("Museum scoring and both quiz rounds passed");
    }
}
