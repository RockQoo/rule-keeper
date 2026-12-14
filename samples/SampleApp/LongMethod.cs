namespace SampleApp;

public static class Report
{
    public static string Build(IReadOnlyList<string> names)
    {
        var builder = new System.Text.StringBuilder();
        builder.AppendLine("report");
        builder.AppendLine("-----");
        foreach (var name in names)
        {
            builder.AppendLine(name);
        }

        builder.AppendLine("first");
        builder.AppendLine("second");
        builder.AppendLine("third");
        builder.AppendLine("fourth");
        builder.AppendLine("fifth");
        builder.AppendLine("sixth");
        builder.AppendLine("seventh");
        builder.AppendLine("eighth");
        builder.AppendLine("ninth");
        builder.AppendLine("tenth");
        builder.AppendLine("eleventh");
        builder.AppendLine("twelfth");
        builder.AppendLine("thirteenth");
        builder.AppendLine("fourteenth");
        builder.AppendLine("fifteenth");
        builder.AppendLine("sixteenth");
        builder.AppendLine("seventeenth");
        builder.AppendLine("eighteenth");
        builder.AppendLine("nineteenth");
        builder.AppendLine("twentieth");
        builder.AppendLine("end");
        return builder.ToString();
    }
}
