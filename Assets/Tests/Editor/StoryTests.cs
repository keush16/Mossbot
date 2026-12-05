using MossBot;
using NUnit.Framework;

public class StoryTests
{
    [Test]
    public void StoryBook_PagesUnlockAtNeed()
    {
        var b = new StoryBook();
        Assert.AreEqual(0, b.PagesOpen);
        Assert.IsTrue(b.Find(0, "note"));
        Assert.IsFalse(b.Find(0, "note"));
        Assert.IsTrue(b.PageOpen(0));
        Assert.IsFalse(b.Find(1, "a"));
        Assert.IsFalse(b.Find(1, "a"));          // duplicate find doesn't count
        Assert.IsFalse(b.Find(1, "b"));
        Assert.AreEqual(2, b.Found(1));
        Assert.IsTrue(b.Find(1, "c"));            // 3rd find opens Z1 page
        Assert.IsFalse(b.Find(1, "d"));
        Assert.IsTrue(b.PageOpen(1));
        Assert.IsFalse(b.PageOpen(2));
        for (int i = 0; i < 3; i++) Assert.IsFalse(b.Find(2, "z2_" + i));
        Assert.IsTrue(b.Find(2, "z2_3"));         // Z2 needs 4
        Assert.AreEqual(3, b.PagesOpen);
        Assert.IsFalse(b.Find(4, "z4"));          // no Z4 story content
        Assert.AreEqual(StoryText.Page[0], StoryText.StartNote);
        Assert.AreEqual("나무가 아파. 고칠 방법 찾아서 금방 올게. 꼬마야, 그동안 애들 물 좀 부탁해.", StoryText.StartNote);
    }
}
