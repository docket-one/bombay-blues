using UnityEngine;

namespace BombayBlues.Experiences
{
    // A car nobody can race in is brought to a stop, and never yours to struggle with: the power is cut and the brakes are on
    // while you still steer. It is over when the car stands, and at the latest after six seconds.
    public sealed class CircuitHalt
    {
        public const float Most = 6f;
        float m_For;

        public CircuitEnd Why { get; private set; }

        // excused: in the hands of the crew, or rolling home over the line. Returns whether it is time to ask what next.
        public bool Follow(CircuitCar car, float seconds, bool excused)
        {
            Why = excused ? CircuitEnd.None : car.Unfit;
            m_For = Why == CircuitEnd.None ? 0f : m_For + seconds;
            return Why != CircuitEnd.None && (car.Speed < 1.5f || m_For >= Most);
        }

        public static string Say(CircuitCar car, CircuitEnd why, string[] corners)
        {
            switch (why)
            {
                case CircuitEnd.Wheel:
                    var gone = 0;
                    var first = -1;
                    for (var i = 0; i < 4; i++)
                        if (car.Wheels[i].Lost)
                            (gone, first) = (gone + 1, first < 0 ? i : first);
                    return gone > 1 ? $"{gone} wheels are gone" : corners[Mathf.Max(first, 0)] + " wheel is gone";
                case CircuitEnd.Tyres:
                    return "Two tyres have burst";
                case CircuitEnd.Brakes:
                    return "The brakes are gone";
                case CircuitEnd.Fuel:
                    return "The tank is empty";
                default:
                    return car.Fire > 0f ? "The engine has burnt out" : "The engine is dead";
            }
        }
    }
}
