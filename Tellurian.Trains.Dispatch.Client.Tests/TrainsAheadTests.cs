using Tellurian.Trains.Dispatch.Client.Lists;

namespace Tellurian.Trains.Dispatch.Client.Tests;

// How many trains ahead a station shows, as chosen on the station page and kept in its address.
[TestClass]
public sealed class TrainsAheadTests
{
    [TestMethod]
    public void TheChoices_AreTenTwentyThirtyAndAll() =>
        Assert.AreEqual("10 20 30 all", string.Join(" ", TrainsAhead.Choices));

    [TestMethod]
    [DataRow(null, "10")]
    [DataRow("20", "20")]
    [DataRow("ALL", "all")]
    [DataRow("15", "10")]
    [DataRow("many", "10")]
    public void TheChoiceInTheAddress_IsOneOfTheChoices(string? value, string choice) =>
        Assert.AreEqual(choice, TrainsAhead.FromQueryValue(value));

    [TestMethod]
    public void TheDefault_NeedsNoAddress()
    {
        Assert.IsNull(TrainsAhead.QueryValueOf("10"));
        Assert.AreEqual("all", TrainsAhead.QueryValueOf("all"));
    }
}
