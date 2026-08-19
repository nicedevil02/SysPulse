using SysPulse.App.Metrics;
using SysPulse.Core.Format;
using SysPulse.Core.I18n;

namespace SysPulse.App.Features;

public sealed class RecommendationItem
{
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string ActionText { get; set; } = string.Empty;
    public uint TargetPid { get; set; }
}

/// <summary>
/// AI / Heuristic Smart Resource Optimization Advisor matching the reference design.
/// </summary>
public static class SmartAdvisor
{
    public static RecommendationItem GenerateRecommendation(List<ProcessInfoItem> processes, bool isPersian)
    {
        if (processes == null || processes.Count == 0)
        {
            return new RecommendationItem
            {
                Title = isPersian ? "سیستم در وضعیت بهینه است" : "System is fully optimized",
                Description = isPersian ? "هیچ پروسه غیرعادی در حال حاضر شناسایی نشد." : "No abnormal resource consumers detected.",
                ActionText = isPersian ? "بررسی مجدد" : "Re-evaluate"
            };
        }

        // Find highest memory consumer among user apps
        var topMem = processes
            .Where(p => p.ProcessId > 4 && !p.Name.Equals("System Idle Process", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(p => p.WorkingSetBytes)
            .FirstOrDefault();

        Span<char> span = stackalloc char[32];

        if (topMem != null && topMem.WorkingSetBytes > 500 * 1024 * 1024) // > 500 MB
        {
            int memLen = ValueFormatter.FormatBytes(span, topMem.WorkingSetBytes);
            string memStr = span[..memLen].ToString();

            var (friendlyName, _, _) = AppClassifier.Classify(topMem.Name, isPersian);

            string desc = isPersian
                ? $"برنامه {friendlyName} بیشترین مقدار حافظه ({memStr}) را استفاده می‌کند. در صورت عدم نیاز، می‌توانید تب‌ها یا پروسه‌های غیرضروری آن را ببندید."
                : $"Application {friendlyName} is consuming the most memory ({memStr}). Consider closing unused tabs or sessions to free resources.";

            return new RecommendationItem
            {
                Title = isPersian ? "پیشنهاد هوشمند" : "Smart Recommendation",
                Description = desc,
                ActionText = isPersian ? "اعمال پیشنهاد ⚡" : "Apply Optimization ⚡",
                TargetPid = topMem.ProcessId
            };
        }

        return new RecommendationItem
        {
            Title = isPersian ? "پیشنهاد هوشمند" : "Smart Recommendation",
            Description = isPersian
                ? "تمام منابع سیستم در وضعیت ایده‌آل هستند و بار پردازشی متعادل است."
                : "All system resources are balanced and running within nominal thresholds.",
            ActionText = isPersian ? "بهینه‌سازی کلی ⚡" : "Optimize All ⚡"
        };
    }
}
