namespace DrivingLessons.Models;

public static class TimeText
{
    public static string Format(int seconds) =>
        seconds <= 0 ? "no time limit"
        : seconds < 60 ? $"{seconds} sec"
        : seconds % 60 == 0 ? $"{seconds / 60} min"
        : $"{seconds / 60} min {seconds % 60} sec";
}