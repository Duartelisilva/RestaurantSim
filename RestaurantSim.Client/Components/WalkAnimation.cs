using System.Globalization;
using RestaurantSim.Client.State;

namespace RestaurantSim.Client.Components;

// Turns a walk into CSS: one @keyframes block per walk (the circle is drawn at the end of its
// path; each keyframe is the offset of an earlier cell from it), played linearly over the walk's
// real duration. Waits are two steps in one cell, so they become a pause.
public static class WalkAnimation
{
    public static string Name(int staffId, StaffMotion motion) => $"walk-{staffId}-{motion.StartTick}";

    public static string Keyframes(int staffId, StaffMotion motion, int cellSize)
    {
        var last = motion.Steps[^1].Cell;
        var frames = motion.Steps.Select(step =>
        {
            var percent = motion.DurationTicks <= 0 ? 100d : (step.Tick - motion.StartTick) * 100d / motion.DurationTicks;
            var dx = (step.Cell.X - last.X) * cellSize;
            var dy = (step.Cell.Y - last.Y) * cellSize;
            return $"{Number(percent)}% {{ transform: translate({dx}px, {dy}px); }}";
        });

        return $"@keyframes {Name(staffId, motion)} {{ {string.Join(" ", frames)} }}";
    }

    public static string Style(int staffId, StaffMotion motion) =>
        $"animation: {Name(staffId, motion)} {Number(motion.DurationSeconds)}s linear 1 both;";

    private static string Number(double value) => Math.Round(value, 2).ToString("0.##", CultureInfo.InvariantCulture);
}
