using System;

namespace SpotlightFetcher
{
    public static class TaskSchedulerHelper
    {
        public const string TaskName = "SpotlightFetcher_AutoSync";

        private const int TaskCreateOrUpdate = 6;
        private const int TaskLogonInteractiveToken = 3;
        private const int TaskTriggerDaily = 2;
        private const int TaskActionExec = 0;

        public static void SetDailySchedule(bool enabled, int hour, int minute, string exePath)
        {
            Type serviceType = Type.GetTypeFromProgID("Schedule.Service");
            if (serviceType == null)
            {
                throw new InvalidOperationException("Windows Task Scheduler service is unavailable.");
            }

            dynamic service = Activator.CreateInstance(serviceType);
            service.Connect();
            dynamic rootFolder = service.GetFolder("\\");

            if (!enabled)
            {
                try
                {
                    rootFolder.DeleteTask(TaskName, 0);
                }
                catch
                {
                    // Task did not exist.
                }
                return;
            }

            dynamic taskDef = service.NewTask(0);
            taskDef.RegistrationInfo.Description = "Automatically fetches horizontal Windows Spotlight wallpapers without modifying originals.";
            taskDef.RegistrationInfo.Author = Environment.UserName;

            taskDef.Settings.Enabled = true;
            taskDef.Settings.StartWhenAvailable = true;
            taskDef.Settings.DisallowStartIfOnBatteries = false;
            taskDef.Settings.StopIfGoingOnBatteries = false;
            taskDef.Settings.ExecutionTimeLimit = "PT5M";

            dynamic trigger = taskDef.Triggers.Create(TaskTriggerDaily);
            DateTime startBoundary = DateTime.Today.AddHours(hour).AddMinutes(minute);
            trigger.StartBoundary = startBoundary.ToString("yyyy-MM-dd'T'HH:mm:ss");
            trigger.DaysInterval = 1;
            trigger.Enabled = true;

            dynamic action = taskDef.Actions.Create(TaskActionExec);
            action.Path = exePath;
            action.Arguments = "--silent";

            rootFolder.RegisterTaskDefinition(
                TaskName,
                taskDef,
                TaskCreateOrUpdate,
                null,
                null,
                TaskLogonInteractiveToken,
                null
            );
        }

        public static string GetStatusSummary()
        {
            try
            {
                Type serviceType = Type.GetTypeFromProgID("Schedule.Service");
                if (serviceType == null)
                {
                    return "Task Scheduler unavailable";
                }

                dynamic service = Activator.CreateInstance(serviceType);
                service.Connect();
                dynamic rootFolder = service.GetFolder("\\");
                dynamic task = rootFolder.GetTask(TaskName);

                bool isEnabled = task.Enabled;
                DateTime nextRun = task.NextRunTime;
                if (!isEnabled)
                {
                    return "Scheduled task exists (disabled)";
                }

                if (nextRun.Year > 1900)
                {
                    return string.Format("Active — next run: {0:g}", nextRun);
                }

                return "Active";
            }
            catch
            {
                return "Not scheduled";
            }
        }
    }
}
