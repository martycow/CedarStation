#if UNITY_EDITOR
using System.Collections.Generic;
using Game.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Editor
{
    /// <summary>
    /// Authoring checks for <see cref="TriggerVolume"/>s in the open scenes.
    /// Shared by the inspector and the Triggers Debugger.
    /// </summary>
    internal static class TriggerValidator
    {
        internal enum Severity { Info, Warning, Error }

        internal readonly struct Issue
        {
            public readonly Severity Severity;
            public readonly string Message;

            public Issue(Severity severity, string message)
            {
                Severity = severity;
                Message = message;
            }
        }

        internal static List<TriggerVolume> FindInOpenScenes()
        {
            var result = new List<TriggerVolume>();
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded)
                    continue;

                foreach (var root in scene.GetRootGameObjects())
                    result.AddRange(root.GetComponentsInChildren<TriggerVolume>(true));
            }

            return result;
        }

        /// <summary>Flags that some Set Flag step in <paramref name="volumes"/> writes.</summary>
        internal static HashSet<string> CollectWrittenFlags(IEnumerable<TriggerVolume> volumes)
        {
            var flags = new HashSet<string>();
            foreach (var volume in volumes)
            {
                foreach (var step in volume.Steps)
                {
                    if (step == null)
                        continue;

                    foreach (var flag in step.FlagsWritten)
                    {
                        if (!string.IsNullOrWhiteSpace(flag))
                            flags.Add(flag);
                    }
                }
            }

            return flags;
        }

        internal static Dictionary<string, int> CountIds(IEnumerable<TriggerVolume> volumes)
        {
            var counts = new Dictionary<string, int>();
            foreach (var volume in volumes)
            {
                counts.TryGetValue(volume.TriggerID, out var n);
                counts[volume.TriggerID] = n + 1;
            }

            return counts;
        }

        internal static List<Issue> Validate(
            TriggerVolume volume,
            ICollection<string> writtenFlags,
            IReadOnlyDictionary<string, int> idCounts)
        {
            var issues = new List<Issue>();

            var col = volume.GetComponent<Collider>();
            if (col == null)
                issues.Add(new Issue(Severity.Error, "No collider."));
            else if (!col.isTrigger)
                issues.Add(new Issue(Severity.Error, "Collider is not a trigger (Is Trigger is off)."));

            if (idCounts != null && idCounts.TryGetValue(volume.TriggerID, out var count) && count > 1)
                issues.Add(new Issue(Severity.Error, $"Trigger ID '{volume.TriggerID}' is used by {count} volumes."));

            if (volume.Steps.Count == 0)
                issues.Add(new Issue(Severity.Info, "No steps. The volume only publishes TriggerFiredEvent."));

            for (var i = 0; i < volume.Steps.Count; i++)
            {
                var step = volume.Steps[i];
                if (step == null)
                {
                    issues.Add(new Issue(Severity.Error, $"Step #{i + 1} is empty or its class was renamed/removed."));
                    continue;
                }

                var stepIssues = new List<string>();
                step.Validate(stepIssues);
                foreach (var message in stepIssues)
                    issues.Add(new Issue(Severity.Error, $"Step #{i + 1}: {message}"));

                if (writtenFlags != null)
                {
                    foreach (var flag in step.FlagsRead)
                    {
                        if (!string.IsNullOrWhiteSpace(flag) && !writtenFlags.Contains(flag))
                            issues.Add(new Issue(Severity.Warning, $"Step #{i + 1} waits for '{flag}', but no trigger in the open scenes sets it."));
                    }
                }
            }

            if (writtenFlags != null)
            {
                foreach (var flag in volume.RequiredFlags)
                {
                    if (!string.IsNullOrWhiteSpace(flag) && !writtenFlags.Contains(flag))
                        issues.Add(new Issue(Severity.Warning, $"Requires '{flag}', but no trigger in the open scenes sets it."));
                }
            }

            return issues;
        }

        internal static Severity Worst(List<Issue> issues)
        {
            var worst = Severity.Info;
            foreach (var issue in issues)
            {
                if (issue.Severity > worst)
                    worst = issue.Severity;
            }

            return worst;
        }
    }
}
#endif
