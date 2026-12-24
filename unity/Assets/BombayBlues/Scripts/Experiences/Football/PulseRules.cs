using UnityEngine;

namespace BombayBlues.Experiences
{
    // How special moves meet. Everything a move does ends as charge on the ball or on a player; when two meet,
    // the charges push against each other and what is left decides, with no dice: docs/references/gfc.md.
    public static class PulseRules
    {
        public enum Nature { None, Ember, Tide, Gale }
        public enum Meeting { Through, Struggle, Loose, Held }

        public const float Best = 160f;
        const float k_Strong = 1.25f, k_Close = 0.1f, k_Loose = 0.7f, k_Fade = 60f, k_Carry = 0.8f;

        // Tide puts out Ember, Ember burns Gale's air, Gale scatters Tide.
        public static float Against(Nature mine, Nature theirs) =>
            mine == Nature.None || theirs == Nature.None || mine == theirs ? 1f :
            (mine, theirs) is (Nature.Tide, Nature.Ember) or (Nature.Ember, Nature.Gale) or (Nature.Gale, Nature.Tide) ? k_Strong : 1f / k_Strong;

        // How well it was performed, 0 to 1: a poor one is still worth using.
        public static float Performed(float timing) => Mathf.Lerp(0.8f, 1.2f, Mathf.Clamp01(timing));

        public static float AfterDistance(float charge, float metres) => charge * Mathf.Exp(-Mathf.Max(0f, metres) / k_Fade);

        // A team-mate strikes a ball that is already charged.
        public static float Chain(float onBall, float added) => Mathf.Min(Best, onBall * k_Carry + added);

        public struct Result
        {
            public Meeting Meeting;
            // Left on the ball, and what the ball keeps of its speed.
            public float Charge, Speed;
        }

        public static Result Meet(float ball, Nature ballNature, float guard, Nature guardNature)
        {
            var push = ball * Against(ballNature, guardNature);
            var hold = guard;
            var most = Mathf.Max(push, hold);
            if (most <= 0f)
                return new Result { Meeting = Meeting.Loose, Speed = 0.4f };
            if (Mathf.Abs(push - hold) <= most * k_Close)
                return new Result { Meeting = Meeting.Struggle, Charge = ball, Speed = 0f };
            if (push > hold)
            {
                var left = 1f - hold / push;
                return new Result { Meeting = Meeting.Through, Charge = ball * left, Speed = Mathf.Sqrt(left) };
            }
            return push > hold * k_Loose
                ? new Result { Meeting = Meeting.Loose, Speed = 0.45f }
                : new Result { Meeting = Meeting.Held };
        }

        // A struggle is settled by who pushes harder, seconds at a time; +1 and the ball goes through, -1 and it's held.
        public static float Struggle(float balance, float attack, float guard, float dt) =>
            Mathf.Clamp(balance + (Mathf.Clamp01(attack) - Mathf.Clamp01(guard)) * dt * 1.4f, -1f, 1f);
    }
}
