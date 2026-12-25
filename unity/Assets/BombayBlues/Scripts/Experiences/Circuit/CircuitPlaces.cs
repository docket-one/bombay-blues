using UnityEngine;

namespace BombayBlues.Experiences
{
    public enum CircuitStyle { Park, Harbour, Sea, Hills, Temple, Air, Lake, Docks, Desert }

    // The nine circuits: our own names and layouts, each in the spirit of a kind of real one. The shapes come from
    // tools/art/circuit/circuits.py; CircuitPlaceSetup builds what stands round them.
    public sealed class CircuitPlace
    {
        public string Name, Known;
        public CircuitStyle Style;
        public int Laps;       // a full race: seven to ten minutes, with a stop
        System.Func<CircuitLine> m_Make;
        CircuitLine m_Line;

        public string Id => Name.Replace(" ", "");
        public CircuitLine Line => m_Line ??= m_Make();
        public bool Street => Style is CircuitStyle.Harbour or CircuitStyle.Sea or CircuitStyle.Docks;

        static Vector2 S(double metres) => new(0f, (float)metres);
        static Vector2 C(double degrees, double radius) => new((float)degrees, (float)radius);

        public static readonly CircuitPlace[] All =
        {
            new()
            {
                Name = "Royal Park", Laps = 7, Known = "Long straights, two chicanes and old trees", Style = CircuitStyle.Park,
                // Milan's is nearly flat; ours climbs through the woods, tips over a crest and dives 24 m to a dip.
                m_Make = () => new CircuitLine(CircuitLine.Through(new Vector2[]
                {
                    new(0, 0), new(0, 200), new(0, 420), new(0, 620), new(2, 690), new(16, 733), new(44, 764), new(56, 806), new(58, 880), new(74, 990), new(128, 1096), new(226, 1168),
                    new(350, 1196), new(450, 1198), new(500, 1186), new(536, 1156), new(580, 1140), new(660, 1138), new(742, 1128), new(798, 1080), new(812, 1006), new(812, 930), new(790, 858),
                    new(726, 806), new(620, 728), new(500, 636), new(400, 540), new(326, 446), new(290, 382), new(288, 326), new(312, 276), new(310, 218), new(284, 160), new(270, 60),
                    new(262, -80), new(256, -230), new(238, -340), new(182, -420), new(98, -440), new(28, -388), new(3, -290), new(0, -150),
                }), new Vector2[]
                {
                    new(0, 7), new(330, 9), new(620, 3), new(790, 1), new(960, 5), new(1180, 16), new(1400, 22), new(1570, 16), new(1740, 9), new(1900, 13), new(2080, 25), new(2250, 31),
                    new(2410, 27), new(2640, 8), new(2820, 3), new(2960, 8), new(3110, 15), new(3280, 13), new(3500, 5), new(3720, 2), new(3920, 5), new(4080, 7),
                }, pitBack: 250f, pitOn: 150f),
            },
            new()
            {
                Name = "Harbour Steps", Laps = 7, Known = "Walls close by, a hairpin, a tunnel and the sea", Style = CircuitStyle.Harbour,
                m_Make = () => new CircuitLine(CircuitLine.Walk(new[]
                {
                    S(184.2), C(18, 260), S(75.2), C(78, 24), S(95.2), C(-16, 170), S(166.0), C(-72, 58), S(52.3), C(82, 34), S(72.9), C(104, 17), S(36.2), C(-166, 15), S(65.6), C(88, 17),
                    S(25.6), C(80, 24), S(80.9), C(34, 190), S(249.2), C(26, 150), S(68.6), C(-48, 24), C(48, 24), S(125.7), C(-76, 38), S(39.5), C(-36, 60), C(36, 60), S(32.9), C(42, 34),
                    C(-42, 34), S(46.0), C(128, 17), S(48.8), C(52, 26), S(205.0),
                }), new Vector2[]
                {
                    new(0, 3), new(180, 5), new(330, 24), new(560, 40), new(720, 44), new(900, 38), new(1130, 24), new(1290, 9), new(1500, 4), new(1800, 2), new(2300, 2),
                }, 9.5f, 2f, bank: 0.35f) { Street = true },
            },
            new()
            {
                Name = "Marine Drive", Laps = 5, Known = "A long sea front, then tight town streets", Style = CircuitStyle.Sea,
                m_Make = () => new CircuitLine(CircuitLine.Walk(new[]
                {
                    S(761.5), C(90.63, 20), S(162.0), C(90.63, 20), S(143.7), C(-87.38, 20), S(198.7), C(-89.37, 20), S(71.5), C(88.62, 18), S(94.7), C(92.65, 18), S(193.4), C(-41.7, 26),
                    C(46.32, 26), S(109.7), C(-79.44, 20), S(55.8), C(88.62, 18), S(86.3), C(-29.79, 60), S(163.1), C(-61.56, 30), S(101.0), C(52.37, 70), S(102.0), C(96.68, 22), S(309.1),
                    C(20.14, 220), S(370.7), C(82.58, 55), S(205.0),
                }), new Vector2[]
                {
                    new(0, 3), new(900, 3), new(1300, 6), new(1700, 9), new(2100, 7), new(2500, 4), new(3000, 3),
                }, 10f, 4f, bank: 0.35f) { Street = true },
            },
            new()
            {
                Name = "Red Hills", Laps = 5, Known = "Forest, and climbs of a hundred metres", Style = CircuitStyle.Hills,
                m_Make = () => new CircuitLine(CircuitLine.Walk(new[]
                {
                    S(139.8), C(164, 19), S(266.3), C(14, 300), S(220.8), C(-34, 90), C(58, 75), C(-26, 140), S(781.3), C(72, 42), C(-66, 40), S(55.0), C(66, 44), S(448.1), C(168, 44), S(54.0),
                    C(-94, 95), S(294.8), C(82, 48), S(18.0), C(-78, 58), S(172.7), C(76, 60), S(99.0), C(22, 400), S(78.0), C(-38, 330), S(69.0), C(-20, 300), S(104.8), C(80, 22), C(-86, 22),
                    S(205.0),
                }), new Vector2[]
                {
                    new(0, 58), new(150, 60), new(330, 44), new(640, 18), new(720, 20), new(900, 52), new(1300, 82), new(1750, 104), new(2000, 98), new(2300, 74), new(2600, 58), new(2950, 34),
                    new(3200, 16), new(3400, 6), new(3800, 14), new(4100, 34), new(4300, 52),
                }, 12.5f, 16f),
            },
            new()
            {
                Name = "Temple Esses", Laps = 7, Known = "One flowing bend after another", Style = CircuitStyle.Temple,
                m_Make = () => new CircuitLine(CircuitLine.Walk(new[]
                {
                    S(466.7), C(52, 130), C(98, 62), S(109.2), C(-48, 95), C(62, 90), C(-58, 85), C(66, 80), C(-60, 95), S(315.0), C(80, 50), S(29.0), C(50, 34), S(66.0), C(-70, 45), S(132.9),
                    C(165, 18), S(129.3), C(-97, 90), S(126.0), C(-20, 190), S(18.0), C(60, 190), S(78.0), C(82, 18), C(-82, 18), S(18.0), C(80, 60), S(205.0),
                }), new Vector2[]
                {
                    new(0, 12), new(450, 4), new(620, 10), new(1000, 30), new(1300, 40), new(1600, 34), new(1900, 30), new(2100, 22), new(2500, 28), new(2800, 32), new(2950, 22),
                }, 12.5f, 14f),
            },
            new()
            {
                Name = "Old Aerodrome", Laps = 6, Known = "Flat, wide and very fast", Style = CircuitStyle.Air,
                m_Make = () => new CircuitLine(CircuitLine.Walk(new[]
                {
                    S(123.2), C(64.78, 170), S(40.3), C(-22.92, 190), S(71.5), C(108.67, 26), S(32.0), C(-122.25, 24), S(38.9), C(-28.65, 120), S(403.2), C(-84.05, 48), S(82.4), C(169.28, 40),
                    S(48.6), C(-9.55, 300), S(76.6), C(100.31, 125), S(262.8), C(-47.75, 130), C(81.5, 95), C(-68.77, 75), C(54.34, 75), C(-26.74, 120), S(423.1), C(117.03, 110), S(529.2),
                    C(-84.05, 26), S(41.3), C(62.69, 34), C(96.13, 50), S(201.1),
                }), new Vector2[]
                {
                    new(0, 6), new(600, 3), new(1400, 6), new(2100, 13), new(2700, 9), new(3300, 5), new(3800, 6),
                }, 12.5f, 16f, bank: 0.4f),
            },
            new()
            {
                Name = "Lake Bowl", Laps = 7, Known = "Runs left round a bowl by the water", Style = CircuitStyle.Lake,
                m_Make = () => new CircuitLine(CircuitLine.Walk(new[]
                {
                    S(126.5), C(-52, 34), C(52, 44), C(-88, 80), S(53.7), C(-20, 300), S(401.0), C(-86, 40), S(149.5), C(-52, 50), S(271.9), C(98, 46), S(34.3), C(94, 52), S(47.2), C(-104, 26),
                    S(94.1), C(96, 22), S(56.5), C(-148, 30), S(199.5), C(-72, 44), S(188.6), C(-30, 300), S(147.1), C(-48, 260), S(205.0),
                }), new Vector2[]
                {
                    new(0, 42), new(200, 38), new(420, 24), new(620, 14), new(1000, 8), new(1300, 16), new(1600, 32), new(1800, 26), new(2000, 18), new(2250, 6), new(2450, 8), new(2700, 24),
                    new(2950, 38),
                }, 12.5f, 14f),
            },
            new()
            {
                Name = "Neon Docks", Laps = 5, Known = "Street corners between lit towers", Style = CircuitStyle.Docks,
                m_Make = () => new CircuitLine(CircuitLine.Walk(new[]
                {
                    S(181.1), C(94.39, 20), S(270.0), C(90.2, 22), S(65.1), C(-83.7, 26), S(154.7), C(58.73, 60), C(81.81, 60), S(120.0), C(-58.97, 36), C(67.12, 34), C(-98.92, 18), S(115.1),
                    C(39.85, 120), S(99.0), C(92.3, 19), S(73.7), C(81.81, 42), S(268.0), C(-83.7, 19), S(63.0), C(-87.51, 17), S(21.0), C(94.39, 17), S(41.5), C(-133.17, 18), S(154.7),
                    C(96.49, 18), S(39.0), C(96.49, 20), S(141.2), C(-79.9, 18), S(27.0), C(92.3, 18), S(205.0),
                }), new Vector2[]
                {
                    new(0, 2), new(700, 2), new(1100, 5), new(1500, 6), new(1900, 4), new(2400, 2),
                }, 9.5f, 2f, bank: 0.2f) { Street = true },
            },
            new()
            {
                Name = "Desert Star", Laps = 6, Known = "Dunes, heat and floodlights", Style = CircuitStyle.Desert,
                m_Make = () => new CircuitLine(CircuitLine.Walk(new[]
                {
                    S(722.4), C(111.99, 22), C(-39.49, 60), C(27.09, 70), S(307.0), C(88.5, 28), S(119.2), C(-59.23, 80), C(55.99, 80), C(-37.29, 90), S(49.2), C(133.66, 22), S(208.9),
                    C(-21.94, 120), C(-100.91, 34), S(216.3), C(-85.56, 36), C(25.29, 90), S(155.7), C(79.47, 80), S(35.1), C(79.47, 44), S(533.5), C(70.44, 34), C(32.51, 60), S(205.0),
                }), new Vector2[]
                {
                    new(0, 10), new(600, 14), new(1000, 24), new(1400, 18), new(1800, 9), new(2300, 7), new(2700, 14), new(3100, 12),
                }, 12.5f, 16f, bank: 0.5f),
            },
        };
    }
}
