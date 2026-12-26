using System.IO;
using System.Linq;
using NUnit.Framework;
using PrismPulse.Meta;

namespace PrismPulse.Tests
{
    public sealed class MetaStruggleTests
    {
        private static HelpOffer Wait(StruggleDetector d, int seconds)
        {
            for (int i = 0; i < seconds; i++) { var o = d.Tick(1f); if (o != HelpOffer.None) return o; }
            return HelpOffer.None;
        }

        private static StruggleDetector Begin(int par = 8, bool canLeave = true) { var d = new StruggleDetector(); d.Begin(par, 0, 4, canLeave); return d; }

        [Test]
        public void NoOfferInTheFirst90Seconds()
        {
            var d = Begin();
            for (int i = 0; i < 60; i++) d.Moved(0);
            for (int i = 0; i < 6; i++) d.Restarted(0);
            Assert.AreEqual(HelpOffer.None, Wait(d, 88));
            Assert.AreEqual(HelpOffer.Hint, Wait(d, 5));
        }

        [Test]
        public void SteadyProgressIsLeftAlone()
        {
            var d = Begin(12);
            for (int lit = 1; lit < 4; lit++)
            {
                Assert.AreEqual(HelpOffer.None, Wait(d, 50));
                d.Moved(lit);
            }
            Assert.AreEqual(HelpOffer.None, Wait(d, 39));
        }

        [Test]
        public void LongThinkingEarnsAHintButAnAbandonedPhoneNothingMore()
        {
            var d = Begin();
            Assert.AreEqual(HelpOffer.Hint, Wait(d, 200));
            Assert.AreEqual(HelpOffer.None, Wait(d, 3600));
        }

        [Test]
        public void LeaveComesOnlyAfterAHint()
        {
            var d = Begin();
            HelpOffer first = HelpOffer.None, second = HelpOffer.None;
            for (int t = 0; t < 900 && second == HelpOffer.None; t++)
            {
                if (t % 5 == 0) d.Moved(1);
                if (t % 60 == 59) d.Restarted(0);
                var o = d.Tick(1f);
                if (o == HelpOffer.None) continue;
                if (first == HelpOffer.None) { first = o; d.HintTaken(); } else second = o;
            }
            Assert.AreEqual(HelpOffer.Hint, first);
            Assert.AreEqual(HelpOffer.LeaveForLater, second);
        }

        [Test]
        public void DailyIsNeverLeftForLater()
        {
            var d = Begin(8, false);
            for (int t = 0; t < 3000; t++)
            {
                if (t % 5 == 0) d.Moved(0);
                if (t % 60 == 59) d.Restarted(0);
                var o = d.Tick(1f);
                Assert.AreNotEqual(HelpOffer.LeaveForLater, o);
                if (o == HelpOffer.Hint) d.HintTaken();
            }
        }

        [Test]
        public void SilentAfterTheSolve()
        {
            var d = Begin();
            for (int i = 0; i < 60; i++) d.Moved(0);
            d.Finished();
            Assert.AreEqual(HelpOffer.None, Wait(d, 600));
        }

        [Test]
        public void EveryTeachingLevelHasItsOwnLine()
        {
            const string levels = "Assets/_Game/Resources/Levels";
            var folder = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (folder != null && !Directory.Exists(Path.Combine(folder.FullName, levels))) folder = folder.Parent;
            if (folder == null) Assert.Ignore("No level files here");
            foreach (string file in Directory.GetFiles(Path.Combine(folder.FullName, levels), "chapter*.txt"))
                foreach (string line in File.ReadAllLines(file))
                {
                    var fields = line.Split('|');
                    if (fields.Length < 4 || !fields[3].StartsWith("teach:")) continue;
                    Assert.IsTrue(ChapterCatalog.HasLesson(fields[3]), fields[0] + " has no lesson for " + fields[3]);
                }
        }

        [Test]
        public void CatalogIsComplete()
        {
            Assert.AreEqual(10, ChapterCatalog.All.Count);
            foreach (var chapter in ChapterCatalog.All)
            {
                Assert.AreEqual(6, chapter.Stories.Count, chapter.Name);
                foreach (var story in chapter.Stories)
                    Assert.LessOrEqual(story.Text.Split(' ').Length, 45, story.Title);
            }
            Assert.AreEqual(60, ChapterCatalog.All.SelectMany(c => c.Stories).Select(s => s.Title).Distinct().Count());
            Assert.AreEqual(ChapterCatalog.Lesson("teach:fiber"), ChapterCatalog.Lesson("teach:fibre"));
            Assert.AreEqual("", ChapterCatalog.Lesson("finale"));
            Assert.AreNotEqual("", ChapterCatalog.Lesson("note:color", 1));
            Assert.AreEqual(ChapterCatalog.Get(4).Line, ChapterCatalog.Lesson("teach:new-thing", 4));
        }
    }
}
