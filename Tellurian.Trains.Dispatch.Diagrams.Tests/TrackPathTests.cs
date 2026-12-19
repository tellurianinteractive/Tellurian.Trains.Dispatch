namespace Tellurian.Trains.Dispatch.Diagrams.Tests;

[TestClass]
public class TrackPathTests
{
    [TestMethod]
    [DataRow(true, 8.0, 38.0)]
    [DataRow(false, 62.0, 92.0)]
    public void PathTurnsAt45DegreesNearTheChosenEnd(bool turnsNearStart, double turnFrom, double turnTo)
    {
        var path = TrackPath.Between(new(0, 0), new(100, 30), isUpright: false, turnsNearStart);

        Assert.AreSequenceEqual(new Point[] { new(0, 0), new(turnFrom, 0), new(turnTo, 30), new(100, 30) }, path.Points);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void PathIsSteeperWhereThereIsNoRoom(bool turnsNearStart)
    {
        var path = TrackPath.Between(new(40, 0), new(0, 100), isUpright: false, turnsNearStart);

        Assert.AreSequenceEqual(new Point[] { new(40, 0), new(32, 0), new(8, 100), new(0, 100) }, path.Points);
    }

    // To the left is up, for a path to the right.
    [TestMethod]
    public void MovedPathKeepsItsDistanceAroundTheTurns()
    {
        var path = TrackPath.Between(new(0, 0), new(100, 30), isUpright: false, turnsNearStart: true);

        var moved = path.MovedLeft(5);

        foreach (var ((from, to), (movedFrom, movedTo)) in path.Pieces.Zip(moved.Pieces))
        {
            var left = (to - from).Unit.Left;
            Assert.AreEqual(5, (movedFrom - from).Dot(left), 0.001);
            Assert.AreEqual(5, (movedTo - to).Dot(left), 0.001);
        }
        Assert.AreEqual(-5, moved.Points[0].Y, 0.001);
    }
}
