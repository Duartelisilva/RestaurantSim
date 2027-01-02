using FluentAssertions;
using RestaurantSim.Client.Components;
using RestaurantSim.Client.State;
using RestaurantSim.Contracts.Events;
using RestaurantSim.Contracts.Snapshot;

namespace RestaurantSim.Client.Tests.Components;

public class WalkAnimationTests
{
    private static PathStepDto Step(int x, int y, long tick) => new(new GridPointDto(x, y), tick);

    private static readonly StaffMotion Motion = new([Step(0, 1, 100), Step(1, 1, 101), Step(1, 1, 102), Step(3, 0, 104)], 100, 4, 4);

    [Fact]
    public void Keyframes_AreTheOffsetsFromTheEndOfThePath_AtTheirShareOfTheDuration()
    {
        var css = WalkAnimation.Keyframes(7, Motion, cellSize: 40);

        css.Should().Be(
            "@keyframes walk-7-100 { " +
            "0% { transform: translate(-120px, 40px); } " +
            "25% { transform: translate(-80px, 40px); } " +
            "50% { transform: translate(-80px, 40px); } " +
            "100% { transform: translate(0px, 0px); } }");
    }

    [Fact]
    public void Style_PlaysTheKeyframesOnceOverTheWalksRealDuration()
    {
        WalkAnimation.Style(7, new StaffMotion(Motion.Steps, 100, 4, 2.5)).Should().Be("animation: walk-7-100 2.5s linear 1 both;");
    }

    [Fact]
    public void ANameIsUniquePerWalk_SoANewWalkRestartsTheAnimation()
    {
        var later = Motion with { StartTick = 200 };

        WalkAnimation.Name(7, later).Should().NotBe(WalkAnimation.Name(7, Motion));
        WalkAnimation.Name(8, Motion).Should().NotBe(WalkAnimation.Name(7, Motion));
    }

    [Fact]
    public void AZeroLengthWalk_DoesNotDivideByZero()
    {
        var motion = new StaffMotion([Step(2, 2, 100)], 100, 0, 0);

        WalkAnimation.Keyframes(1, motion, 40).Should().Contain("100% { transform: translate(0px, 0px); }");
    }
}
