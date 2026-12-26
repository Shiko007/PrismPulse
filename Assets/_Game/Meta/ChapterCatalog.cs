using System;
using System.Collections.Generic;

namespace PrismPulse.Meta
{
    /// <summary>A true, short fact about light. Revealed by playing.</summary>
    public sealed class LightStory
    {
        public readonly string Title;
        public readonly string Text;
        public LightStory(string title, string text) { Title = title; Text = text; }
    }

    public sealed class ChapterInfo
    {
        public readonly int Number;
        public readonly string Name;
        /// <summary>One short line about the idea in the spotlight. Every chapter mixes several.</summary>
        public readonly string Line;
        /// <summary>Shown once, when the sculpture is finished.</summary>
        public readonly string Ending;
        /// <summary>0xRRGGBB. Light enough to carry dark text and to be read on the dark background.</summary>
        public readonly int Accent;
        public readonly IReadOnlyList<LightStory> Stories;

        public ChapterInfo(int number, string name, string line, string ending, int accent, params LightStory[] stories)
        {
            Number = number;
            Name = name;
            Line = line;
            Ending = ending;
            Accent = accent;
            Stories = stories;
        }
    }

    /// <summary>Names, colours, light stories and teaching lines. All text of the campaign is here.</summary>
    public static class ChapterCatalog
    {
        private static LightStory S(string title, string text) => new LightStory(title, text);

        public static readonly IReadOnlyList<ChapterInfo> All = new[]
        {
            new ChapterInfo(1, "First Light", "Mirrors, colours that add up, glass, and the first prism.",
                "Mirrors, colours, glass: you know the first tricks now. Every chapter from here mixes them.", 0xFFC46B,
                S("Equal angles", "Light leaves a mirror at the same angle at which it arrived. Heron of Alexandria showed, about two thousand years ago, that this is also the shortest path from lamp to eye by way of the mirror."),
                S("Seven times around", "In empty space, light covers about 300,000 kilometres every second. In that single second it could circle the Earth more than seven times."),
                S("Mirrors on the Moon", "Apollo astronauts left reflectors on the Moon. Laser pulses sent from Earth still bounce back from them after about two and a half seconds. They show that the Moon moves away by almost 4 centimetres a year."),
                S("Old sunlight", "Sunlight needs a little more than eight minutes to reach us. If the Sun changed right now, nobody on Earth could know about it until those eight minutes had passed."),
                S("Why paper is no mirror", "White paper sends back most of the light that falls on it, much like a mirror. But its surface is rough, so the light leaves in every direction, and no picture survives."),
                S("Front and back", "A mirror doesn't swap left and right. It swaps front and back. Point to the right and your reflection points the same way. Point at the mirror and it points back at you.")),

            new ChapterInfo(2, "Two Ways", "Colour mirrors, bent light and fibres: one beam becomes many.",
                "One beam became many, and none of them was lost. You know how to share light now.", 0x9CCBFF,
                S("The window at night", "Glass always reflects a little: about 8 percent of the light that meets a window straight on. By day the bright view hides it. At night, from a lit room, the window turns into a mirror."),
                S("No such thing as one-way glass", "A “one-way” mirror works in both directions. It passes part of the light and reflects part of it, from either side. It only seems one-way because one room is bright and the other is dark."),
                S("Listening to space", "The LIGO detectors split a laser beam and send it down two arms, each 4 kilometres long. In 2015 they caught a wave in space itself. It changed the arms by far less than the width of a proton."),
                S("One photon, one place", "Light comes in tiny portions called photons. Send a single photon to a half-silvered mirror, with a detector on each path, and only one detector ever clicks. A photon is never caught in halves."),
                S("The beam that found nothing", "In 1887 Michelson and Morley split a beam to measure Earth's motion through the “ether”, which was thought to carry light. They found almost nothing. Einstein's relativity later explained why no ether is needed."),
                S("Words in the air", "A teleprompter is a slanted sheet of glass in front of a camera. It reflects the text to the speaker, while the camera looks straight through the same glass and sees no words.")),

            new ChapterInfo(3, "Mixing", "Every trick you know, and colours that add up.",
                "Red, green and blue: three lamps, and every colour here came from them.", 0xFF8FD6,
                S("The first colour projection", "In 1861 James Clerk Maxwell showed a ribbon in colour by projecting three black and white photographs through red, green and blue filters, one on top of the other. Your screen still works with these three colours."),
                S("Yellow without yellow", "Most screens make no yellow light at all. They show red and green dots so close together that they merge. Your eyes answer as they would to real yellow light."),
                S("Three kinds of cones", "Most people have three kinds of colour-sensing cells in their eyes, called cones. Each answers to a different range of light. Your brain compares the three signals, and the result is colour."),
                S("The colour that isn't there", "Look for magenta in a rainbow and you won't find it. No single wavelength of light looks magenta. You see it when red and blue light arrive together, with little green."),
                S("Paint is different", "Mix paints and the result gets darker, because each paint takes some light away. Mix lights and the result gets brighter, because each lamp adds more. In this game, light only adds."),
                S("White from blue", "Most white LEDs start with a blue light. A coating turns part of the blue into a broad yellow glow. Blue and yellow light together look white to your eyes.")),

            new ChapterInfo(4, "Stained Glass", "Glass that keeps some colours, among everything else.",
                "Every pane took something away, and what was left was exactly right.", 0x6BE3A4,
                S("Gold makes red", "Tiny grains of gold in glass can turn it deep ruby red. The grains are far smaller than a wavelength of light. They absorb much of the green and blue and let the red pass."),
                S("The cup of two colours", "The Lycurgus Cup, made by Romans in the 4th century, looks green when light falls on it from the front, and red when light shines through it. Fine particles of gold and silver in the glass do this."),
                S("Where the light goes", "A red filter doesn't paint light red. White light already contains red. The filter absorbs the other colours, and their energy warms the glass by a tiny amount."),
                S("Why leaves are green", "Leaves live on light, but not on all of it equally. Chlorophyll absorbs red and blue light best. More of the green is sent back, and that is what we see."),
                S("Red fades first", "Water absorbs red light much faster than blue. A few tens of metres down, hardly any red is left, and a red fish looks dark. A diver's lamp brings its colour back."),
                S("Lines in the sunlight", "In the 1810s Joseph von Fraunhofer mapped hundreds of dark lines in the colours of the Sun. Most of them are colours absorbed by gases around the Sun before the light sets out to us.")),

            new ChapterInfo(5, "Carry", "More pieces may travel.",
                "You found the right place for everything. Light only had to follow.", 0xFFA468,
                S("The quickest way", "In the 17th century Pierre de Fermat proposed that light takes the quickest path, not the shortest one. This explains why it bends when it enters water, where it moves more slowly."),
                S("Beams don't collide", "Cross the beams of two torches and nothing happens. Each goes on as if the other were not there. In everyday life, light passes through light without a trace."),
                S("A picture through a hole", "Let light into a dark room through one tiny hole, and an upside-down picture of the outside appears on the far wall. Chinese scholars described this more than two thousand years ago."),
                S("Invisible beams", "You can't see a beam of light from the side. What you see is dust or mist that scatters some of it towards you. In clean, empty space, even a bright beam is invisible."),
                S("I see you, you see me", "If you can see someone's eyes in a mirror, that person can see yours. Any path that light can take in one direction, it can also take in the other."),
                S("Bent by the Sun", "In 1919 astronomers photographed stars near the Sun during a total eclipse. The stars seemed slightly out of place. The Sun's gravity had bent their light, as Einstein had predicted.")),

            new ChapterInfo(6, "Spectrum", "White light opens up, and closes again.",
                "Apart or together, it was always the same light. You can now take it both ways.", 0xBCA2FF,
                S("Newton's second prism", "Newton sent one colour from a prism through a second prism. It bent again, but stayed the same colour. So the glass doesn't make the colours. They were in the white light all along."),
                S("And back again", "Newton also brought the separated colours together again. The result was white light, as before. In this game, a prism does both jobs too."),
                S("A rainbow of your own", "Each raindrop sends only one colour of the rainbow to your eyes. The person beside you gets light from other drops. So no two people see exactly the same rainbow."),
                S("Warmth beyond red", "In 1800 William Herschel held thermometers in the colours of a spectrum. The one just beyond red, in what looked like darkness, warmed up the most. He had found infrared light."),
                S("Found in the Sun first", "In 1868 astronomers saw a yellow line in the Sun's light that matched no known element. It was named helium, after the Greek word for the Sun. It was isolated on Earth only in 1895."),
                S("What stars are made of", "Every element leaves its own pattern of lines in a spectrum. From such patterns, Cecilia Payne worked out in 1925 that stars are made mostly of hydrogen and helium.")),

            new ChapterInfo(7, "Colour Mirrors", "One colour turns, the others pass.",
                "Thin layers, clean colours. You sorted light more neatly than any paint could.", 0x58DDD6,
                S("The colours of a bubble", "Soap film has no colour of its own. Light reflects from its front and from its back, and the two reflections meet. Some colours grow stronger and others cancel out."),
                S("The dark spot", "Watch a standing soap film drain. Just before it bursts, its top often looks black. There the film is much thinner than a wavelength of light, and the two reflections cancel each other."),
                S("Blue without blue", "The bright blue wings of many Morpho butterflies contain no blue pigment. Tiny layered ridges on their scales reflect blue light strongly. The colour comes from shape, not from dye."),
                S("Clear lenses, purple shine", "Camera lenses have thin coatings that make reflections cancel, so more light gets through. It doesn't work equally well for all colours, so a faint purple or green shine often remains."),
                S("Three mirrors in a projector", "Many projectors use colour mirrors like the ones in this game. They split white light into red, green and blue, make a picture with each, and join the three again."),
                S("A golden telescope", "The mirrors of the James Webb Space Telescope wear a layer of gold only about 100 nanometres thick. Gold reflects infrared light extremely well, and infrared is what the telescope was built to see.")),

            new ChapterInfo(8, "Bent Light", "Straight is no longer the only way.",
                "You left the straight lines behind and still arrived in the right place.", 0x7FB2FF,
                S("Slower in glass", "In window glass, light moves about a third slower than in empty space. When a beam meets the glass at a slant, one side of it slows down first, and the beam turns."),
                S("The fish isn't there", "Light from a fish bends as it leaves the water. Your brain assumes that it came straight, so the fish looks nearer to the surface than it really is."),
                S("A sunset already over", "Air bends sunlight a little. When the Sun seems to touch the horizon, it has in fact already sunk below it. You are looking at a Sun that is no longer in your line of sight."),
                S("Why diamonds sparkle", "In a diamond, light moves at only about 40 percent of its speed in empty space, and bends strongly. In a well-cut stone, most of the light is reflected inside until it leaves through the top."),
                S("Water on the road", "On a hot day, the air just above a road is warmer and thinner than the air higher up. It bends light from the sky up towards your eyes. The puddle ahead is a piece of sky."),
                S("Older than its name", "The rule for how light bends is named after Willebrord Snell, who found it in 1621. The scholar Ibn Sahl, working in Baghdad, already used an equal rule in a text from about the year 984.")),

            new ChapterInfo(9, "Light Guides", "In at one end, out at the other, again and again.",
                "You sent light around every corner. Much of the world's talk travels the same way.", 0xFF9C94,
                S("A perfect mirror", "Light inside glass that meets the surface at a flat enough angle can't get out. All of it is reflected. No metal mirror does this as well. It is what keeps light inside a fibre."),
                S("Light under the sea", "When you open a page from another continent, it almost certainly reaches you as light. Glass fibres in cables on the sea floor carry nearly all data between continents."),
                S("Thinner than a hair", "In a long-distance fibre, light travels in a glass core about 9 thousandths of a millimetre wide. That is roughly a tenth of the width of a human hair."),
                S("Light in falling water", "In the early 1840s Daniel Colladon showed in Geneva that light can follow a curved jet of water. It was reflected inside the stream all the way down. Fibres use the same effect."),
                S("Very clear glass", "Around 1966 Charles Kao argued that impurities, not glass itself, were dimming the light in fibres. He was right. In a modern fibre, light can go about 15 kilometres before half of it is lost."),
                S("The diver's window", "A diver who looks up sees the whole sky pressed into one bright circle. Outside this circle, the surface is a mirror that shows the water below.")),

            new ChapterInfo(10, "Aurora", "Everything you know, together.",
                "Reflection, colour, prisms, fibres: all of it is yours. Thank you for playing with light.", 0x7FF0C4,
                S("Air that glows", "Particles from space, guided by Earth's magnetic field, strike oxygen and nitrogen high above us. The gas takes up energy and gives it back as light. That is the aurora."),
                S("Green below, red above", "The common green of an aurora comes from oxygen, mostly 100 to 150 kilometres up. Oxygen higher than about 200 kilometres can glow red. So the colour tells you the height."),
                S("The night of 1859", "In September 1859 a huge solar storm lit up skies as far south as Cuba. Some telegraph operators unplugged their batteries and went on sending messages with the current from the storm alone."),
                S("Lights on Jupiter", "Jupiter has auroras too. They cover areas larger than the Earth and, unlike ours, they never stop. The Hubble Space Telescope has photographed them many times."),
                S("A narrow window", "Radio waves, infrared, X-rays and the light you see are all the same kind of wave. Only the wavelength differs. Your eyes catch just a very thin slice of it."),
                S("The oldest light", "The oldest light we can detect set out about 380,000 years after the Big Bang. It has travelled for more than 13 billion years, and it still arrives from every direction in the sky, as faint microwaves."))
        };

        public static ChapterInfo Get(int chapter)
        {
            if (chapter < 1 || chapter > All.Count) throw new ArgumentOutOfRangeException(nameof(chapter));
            return All[chapter - 1];
        }

        public static LightStory Story(int chapter, int story) => Get(chapter).Stories[story - 1];

        // A line on a full puzzle. Lessons are small and easy, these levels are not.
        private static readonly Dictionary<string, string> Notes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["note:color"] = "Two colours now. A crystal lights up only when it gets exactly its own colour."
        };

        private static readonly Dictionary<string, string> Lessons = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["teach:turn"] = "Tap the mirror to turn it. Send the light to the crystal.",
            ["teach:mirror"] = "A mirror turns light around a corner. Two mirrors, two corners.",
            ["teach:path"] = "Follow the light from the lamp, one mirror at a time.",
            ["teach:choice"] = "You don't need every mirror here. Undo and restart are free, so try things out.",
            ["teach:undo"] = "Undo and restart are free. Try things out.",
            ["teach:color"] = "A crystal lights up only when it gets exactly its own colour.",
            ["teach:mixing"] = "Colours that meet in a crystal add up. Red and blue make magenta.",
            ["teach:lamp"] = "A lamp on a round mount turns too. Tap it.",
            ["teach:filter"] = "Coloured glass lets only its own colour through. White light holds them all.",
            ["teach:carry"] = "Drag the piece to the empty gear.",
            ["teach:swap"] = "Drag a piece onto another one and they change places.",
            ["teach:prism"] = "A prism opens white light into red, green and blue.",
            ["teach:prism-join"] = "A prism also works backwards: red, green and blue become white.",
            ["teach:dichroic"] = "A colour mirror reflects its own colour and lets the others pass.",
            ["teach:dichroic-chain"] = "What one colour mirror lets through, the next one can sort again.",
            ["teach:wedge"] = "A wedge bends light onto the diagonal.",
            ["teach:diagonal"] = "A flat mirror sends diagonal light back like a ball from a wall.",
            ["teach:flatmirror"] = "A flat mirror sends diagonal light back like a ball from a wall.",
            ["teach:fiber"] = "Light that enters one end of a fibre leaves at its other end.",
            ["teach:fiber-ends"] = "Turn one end of the fibre to catch the light, and the other end to aim it.",
            ["teach:spectrum"] = "Open the white light with the prism, then guide each colour on its own.",
            ["teach:journey"] = "Everything works together now. Follow one colour at a time.",
            ["teach:wall"] = "Dark blocks stop the light. Find a way around them."
        };

        // Guided lessons: the piece to touch is marked after every move, with a line for each step. The last line stays.
        private static readonly Dictionary<string, string[]> Steps = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["teach:turn"] = new[] { "Bring the light to the crystal. Tap the glowing mirror to turn it." },
            ["teach:mirror"] = new[] { "The dots show where the light goes after your next tap. Tap the mirror.", "Good. Now the dots point up to the crystal. Tap this mirror too." },
            ["teach:mixing"] = new[] { "This crystal wants magenta: red and blue together. Bring the blue light in." },
            ["teach:filter"] = new[] { "New: coloured glass. Only its own colour gets through. Use the red glass." },
            ["teach:carry"] = new[] { "New: this piece can move. Drag it to the empty gear." },
            ["teach:prism"] = new[] { "New: a prism. It opens white light into red, green and blue. Tap it." },
            ["teach:dichroic"] = new[] { "New: a colour mirror. It turns its own colour, the others go straight on." },
            ["teach:wedge"] = new[] { "New: a wedge. It bends the light onto the diagonal." },
            ["teach:fiber"] = new[] { "New: a fibre. Light goes in at one end and comes out at the other." }
        };

        // Lessons about the preview marks. Without the marks (a setting) the other lines are used.
        private static readonly Dictionary<string, string> MarkLessons = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["teach:path"] = "The curves show how a mirror will bend light. The dots show your next tap."
        };
        private static readonly Dictionary<string, string[]> StepsWithoutMarks = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["teach:mirror"] = new[] { "Tap the glowing mirror to send the light to the next one.", "Good. Now the next mirror sends the light up to the crystal." }
        };

        /// <summary>True if this lesson explains the dots: where light goes after the next tap.</summary>
        public static bool ExplainsDots(string tag) => string.Equals(tag, "teach:mirror", StringComparison.OrdinalIgnoreCase);
        /// <summary>True if this lesson explains the curves: how a mirror will bend light.</summary>
        public static bool ExplainsCurves(string tag) => tag != null && MarkLessons.ContainsKey(tag);

        /// <summary>True if every move of this lesson is shown.</summary>
        public static bool IsGuided(string tag) => tag != null && Steps.ContainsKey(tag);

        /// <summary>What to do after this many moves of a guided lesson, or null.</summary>
        public static string Step(string tag, int moves, bool marks = true)
        {
            if (tag == null || !Steps.TryGetValue(tag, out var lines)) return null;
            if (!marks && StepsWithoutMarks.TryGetValue(tag, out var plain)) lines = plain;
            return lines[Math.Min(Math.Max(0, moves), lines.Length - 1)];
        }

        private static readonly Dictionary<string, string> Aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["teach:source"] = "teach:lamp", ["teach:lamps"] = "teach:lamp", ["teach:turnlamp"] = "teach:lamp",
            ["teach:colour"] = "teach:color", ["teach:target"] = "teach:color",
            ["teach:mix"] = "teach:mixing", ["teach:merge"] = "teach:mixing",
            ["teach:fibre"] = "teach:fiber", ["teach:socket"] = "teach:carry", ["teach:flat"] = "teach:flatmirror"
        };

        /// <summary>True if this tag has a line of its own. The tests check it for every level file.</summary>
        public static bool HasLesson(string tag) => tag != null && (Lessons.ContainsKey(tag) || Aliases.ContainsKey(tag));

        /// <summary>
        /// The one-line lesson for a level tag, or "" if the level teaches nothing. A teaching tag that is not known
        /// falls back to the idea of its chapter.
        /// </summary>
        public static string Lesson(string tag, int chapter = 0, bool marks = true)
        {
            if (string.IsNullOrEmpty(tag)) return "";
            if (Notes.TryGetValue(tag, out string note)) return note;
            if (!tag.StartsWith("teach:", StringComparison.OrdinalIgnoreCase)) return "";
            if (Aliases.TryGetValue(tag, out string alias)) tag = alias;
            if (marks && MarkLessons.TryGetValue(tag, out string about)) return about;
            if (Lessons.TryGetValue(tag, out string line)) return line;
            return chapter >= 1 && chapter <= All.Count ? Get(chapter).Line : "";
        }
    }
}
