using System.Text.Json;
using LouisAgent.Choices;
using LouisAgent.Web.Now.Phases;

namespace LouisAgent.SiteNow.Reading.Planning;

/// <summary>Converts the public rows to the work and milestones the report displays.</summary>
internal static class PlanningFeed
{
    /// <summary>Rejects an empty or malformed feed so the cache keeps the last good report.</summary>
    public static PlanningCopy Read(PlanningRow[]? rows)
    {
        if (rows is not { Length: > 0 }) throw new JsonException("Missing public work rows.");
        var work = new List<PlanningWorkItem>();
        var milestones = new List<PlanningMilestone>();
        foreach (var row in rows)
        {
            if (row is null || string.IsNullOrWhiteSpace(row.Name) ||
                row.Status is not ("In progress" or "Not started" or "Done"))
                throw new JsonException("Invalid public work row.");

            if (row.Kind == "Milestone" && row.Number is { } number)
            {
                string prefix = $"Milestone {number} · ";
                string name = row.Name.StartsWith(prefix, StringComparison.Ordinal)
                    ? row.Name[prefix.Length..]
                    : row.Name;
                milestones.Add(new PlanningMilestone(number, name, row.Status, row.Expected ?? "",
                    [.. ItemId.AllIn(row.References ?? "")], NowDetailReader.Read(row.Detail ?? "")));
                continue;
            }

            if (row.Kind is not ("Feature" or "Fix" or "Cleanup") || !ItemId.TryParse(row.Id, out var id))
                throw new JsonException("Invalid work kind or ID.");
            work.Add(new PlanningWorkItem(id, row.Name, row.Status, row.Completed, row.Children,
                Phase(row.Phase ?? ""), NowDetailReader.Read(row.Detail ?? "")));
        }

        return new PlanningCopy(work, milestones);
    }

    private static WorkPhase? Phase(string value)
    {
        if (value.Equals("Waiting for evidence", StringComparison.OrdinalIgnoreCase)) return WorkPhase.Waiting;
        return SettingChoice.TryParse<WorkPhase>(value, out var phase) ? phase : null;
    }
}
