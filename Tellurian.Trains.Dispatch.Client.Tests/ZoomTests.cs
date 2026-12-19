using System.Globalization;
using Tellurian.Trains.Dispatch.Client.Components;

namespace Tellurian.Trains.Dispatch.Client.Tests;

[TestClass]
public sealed class ZoomTests
{
    // Swedish has a comma as decimal separator, which CSS does not take.
    [TestMethod]
    public void ZoomStaysWithinItsLimits_AndItsFactorIsForCssInAnyLanguage()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("sv-SE");
        var zoom = default(Zoom);
        Assert.AreEqual("1", zoom.Out().Factor);
        Assert.IsTrue(zoom.IsAllSeen);
        Assert.AreEqual("1.4", zoom.In().Factor);
        Assert.AreEqual(zoom, zoom.In().Out());

        for (var i = 0; i < 10; i++) zoom = zoom.In();

        Assert.IsTrue(zoom.IsGreatest);
        Assert.AreEqual(zoom, zoom.In());
    }
}
