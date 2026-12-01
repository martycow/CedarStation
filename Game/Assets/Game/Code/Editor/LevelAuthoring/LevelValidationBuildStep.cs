using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace Editor.LevelAuthoring
{
    /// <summary>
    /// Runs the level validator before every player build and stops the build on errors.
    /// Toggle: Cedar Station/Validate Levels Before Build.
    /// </summary>
    public sealed class LevelValidationBuildStep : IPreprocessBuildWithReport
    {
        private const string MenuPath = "Cedar Station/Validate Levels Before Build";
        private const string PrefsKey = "Cedar.LevelValidator.BeforeBuild";

        private static bool Enabled
        {
            get => EditorPrefs.GetBool(PrefsKey, true);
            set => EditorPrefs.SetBool(PrefsKey, value);
        }

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (!Enabled)
                return;

            var issues = LevelValidator.ValidateAll();
            LevelValidator.LogToConsole(issues);

            var errors = issues.Count(i => i.Severity == LevelIssueSeverity.Error);
            if (errors > 0)
            {
                throw new BuildFailedException(
                    $"Level validation found {errors} error(s). See the Console or Cedar Station/Validate Levels. " +
                    $"To build anyway, turn off '{MenuPath}'.");
            }
        }

        [MenuItem(MenuPath, priority = 102)]
        private static void Toggle() => Enabled = !Enabled;

        [MenuItem(MenuPath, true)]
        private static bool ToggleValidation()
        {
            Menu.SetChecked(MenuPath, Enabled);
            return true;
        }
    }
}
