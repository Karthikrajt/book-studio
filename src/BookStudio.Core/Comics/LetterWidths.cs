namespace BookStudio.Core.Comics;

/// <summary>How wide the letters of the comic lettering fonts are, in thousandths of the type size, read from the font
/// files (Nunito Bold, Noto Sans Tamil Bold) after joining. A Tamil letter and its vowel sign are one shape, and the
/// shape is often much wider than the letter, so the width is kept for each pair.</summary>
internal static class LetterWidths
{
    private const int Other = 650;
    private const string Vowels = "அஆஇஈஉஊஎஏஐஒஓஔஃ";
    private const string Consonants = "கஙசஞடணதநபமயரலவழளறனஜஷஸஹஶ";
    private const string Signs = "\u0BBE\u0BBF\u0BC0\u0BC1\u0BC2\u0BC6\u0BC7\u0BC8\u0BCA\u0BCB\u0BCC\u0BCD";

    /// <summary>Nunito Bold, space to ~.</summary>
    private static readonly int[] Latin =
    [
        271, 248, 448, 600, 600, 945, 726, 243, 358, 358, 453, 600, 248, 434, 248, 313, 600, 600, 600, 600, 600, 600,
        600, 600, 600, 600, 248, 248, 600, 600, 600, 459, 950, 744, 688, 680, 762, 597, 562, 736, 773, 282, 354, 665,
        562, 868, 748, 785, 652, 785, 686, 631, 621, 738, 713, 1113, 672, 618, 605, 354, 313, 354, 600, 500, 377,
        547, 600, 472, 600, 542, 364, 604, 585, 255, 259, 536, 319, 877, 585, 576, 600, 600, 392, 488, 384, 579, 527,
        853, 546, 526, 474, 391, 288, 391, 600,
    ];

    /// <summary>Space to ~ inside Tamil words: figures and marks from the Tamil font, letters from Nunito.</summary>
    private static readonly int[] LatinInTamil =
    [
        260, 306, 479, 666, 600, 901, 726, 273, 349, 349, 553, 572, 290, 322, 285, 426, 572, 572, 572, 572, 572, 572,
        572, 572, 572, 572, 285, 290, 572, 572, 572, 469, 950, 744, 688, 680, 762, 597, 562, 736, 773, 282, 354, 665,
        562, 868, 748, 785, 652, 785, 686, 631, 621, 738, 713, 1113, 672, 618, 605, 341, 426, 341, 626, 411, 377,
        547, 600, 472, 600, 542, 364, 604, 585, 255, 259, 536, 319, 877, 585, 576, 600, 600, 392, 488, 384, 579, 527,
        853, 546, 526, 474, 385, 551, 385, 572,
    ];

    private static readonly int[] VowelWidths =
    [
        1220, 1446, 1230, 843, 1088, 1682, 878, 878, 1123, 1126, 1126, 2297, 989,
    ];

    /// <summary>A row for the letter alone and one for each sign of <see cref="Signs"/>, in the order of <see cref="Consonants"/>.</summary>
    private static readonly int[][] ConsonantWidths =
    [
        [915, 1183, 808, 1358, 743, 1833, 912, 890, 831, 936, 1037, 693, 1117, 1142, 936, 1175, 971, 1359, 1123, 1528, 1421, 1778, 1291],
        [1608, 1876, 1501, 2051, 1436, 2526, 1605, 1583, 1524, 1629, 1730, 1386, 1810, 1835, 1629, 1868, 1664, 2052, 1816, 2221, 2114, 2471, 1984],
        [1223, 1491, 1116, 1666, 870, 2141, 1220, 1198, 1139, 1244, 1345, 1001, 1424, 1450, 1244, 1483, 1279, 1667, 1431, 1836, 1728, 2086, 1599],
        [915, 1183, 860, 1358, 870, 1885, 912, 890, 831, 936, 1037, 745, 1117, 1142, 936, 1227, 971, 1411, 1123, 1528, 1421, 1778, 1291],
        [1175, 1183, 956, 1384, 1146, 2083, 1204, 1207, 831, 1232, 1037, 1174, 1421, 1142, 1228, 1650, 1281, 1609, 1678, 2069, 1976, 2333, 1846],
        [1504, 1403, 1370, 1759, 1046, 2457, 1578, 1581, 1051, 1399, 1256, 1346, 1795, 1362, 1401, 1831, 1655, 1983, 2024, 2414, 2322, 2679, 2192],
        [1901, 2169, 1794, 2344, 1729, 2819, 1898, 1876, 1817, 1922, 2023, 1679, 2103, 2128, 1922, 2161, 1957, 2345, 2109, 2514, 2407, 2764, 2277],
        [1699, 1967, 1592, 2142, 1527, 2617, 1696, 1674, 1615, 1720, 1821, 1477, 1901, 1926, 1720, 1959, 1755, 2143, 1907, 2312, 2205, 2562, 2075],
        [2202, 2470, 2095, 2645, 2030, 3120, 2199, 2177, 2118, 2223, 2324, 1980, 2404, 2429, 2223, 2462, 2258, 2646, 2410, 2815, 2708, 3065, 2578],
        [2594, 2862, 2487, 3037, 2422, 3512, 2591, 2569, 2510, 2615, 2716, 2372, 2796, 2821, 2615, 2854, 2650, 3038, 2802, 3207, 3100, 3457, 2970],
        [2392, 2660, 2285, 2835, 2220, 3310, 2389, 2367, 2308, 2413, 2514, 2170, 2594, 2619, 2413, 2652, 2448, 2836, 2600, 3005, 2898, 3255, 2768],
        [3076, 3344, 2969, 3519, 2904, 3963, 3073, 3051, 2992, 3097, 3198, 2823, 3278, 3303, 3097, 3305, 3132, 3489, 3284, 3689, 3582, 3939, 3452],
        [915, 1183, 808, 1358, 743, 1833, 912, 890, 831, 936, 1037, 693, 1117, 1142, 936, 1175, 971, 1359, 1123, 1528, 1421, 1778, 1291],
    ];

    /// <summary>The width of <paramref name="text"/> in thousandths of the type size.</summary>
    public static int Of(string text, bool tamil)
    {
        var total = 0;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c is >= ' ' and <= '~')
            {
                total += (tamil ? LatinInTamil : Latin)[c - ' '];
            }
            else if (Consonants.IndexOf(c) is >= 0 and var letter)
            {
                var sign = i + 1 < text.Length ? Signs.IndexOf(text[i + 1]) : -1;
                total += ConsonantWidths[sign + 1][letter];
                i += sign >= 0 ? 1 : 0;
            }
            else if (Vowels.IndexOf(c) is >= 0 and var vowel)
            {
                total += VowelWidths[vowel];
            }
            else
            {
                total += c switch { '\u2018' or '\u2019' => 269, '\u201C' or '\u201D' => 497, '\u2026' => 855, '\u2013' => 500, '\u2014' => 1000, _ => Other };
            }
        }

        return total;
    }
}
