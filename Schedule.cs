using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Principal;

namespace RestReminder
{
    internal static class Schedule
    {
        internal const string TaskName = "RestReminder.2300";
        private const string Source = "RestReminder.2300/{5664E798-BE57-4C48-88C1-D45D9E8BCF87}";
        private const string Arguments = "--scheduled";
        private const int InteractiveToken = 3, LeastPrivilege = 0, IgnoreNew = 2;
        private const int Daily = 2, Execute = 0, Create = 2, Update = 4;

        internal static bool IsEnabled() => WithTask("查询", (service, folder, task, sid) =>
        {
            if (task is null) return false;
            dynamic definition = task.Definition;
            return task.Enabled && definition.Triggers.Count == 1 &&
                definition.Triggers[1].Enabled && File.Exists((string)definition.Actions[1].Path);
        });

        internal static void Disable() => WithTask("删除", (service, folder, task, sid) =>
        {
            if (task != null)
                folder.DeleteTask(TaskName, 0);
            return false;
        });

        internal static void Enable() => WithTask("设置", (service, folder, task, sid) =>
        {
            dynamic definition = service.NewTask(0);
            definition.RegistrationInfo.Source = Source;
            definition.RegistrationInfo.Description = "每天 23:00 提醒休息，倒计时结束后让电脑休眠。";
            definition.Principal.UserId = sid;
            definition.Principal.LogonType = InteractiveToken;
            definition.Principal.RunLevel = LeastPrivilege;

            dynamic settings = definition.Settings;
            settings.Enabled = true;
            settings.DisallowStartIfOnBatteries = false;
            settings.StopIfGoingOnBatteries = false;
            settings.StartWhenAvailable = false;
            settings.WakeToRun = false;
            settings.MultipleInstances = IgnoreNew;
            settings.ExecutionTimeLimit = "PT2H";

            dynamic trigger = definition.Triggers.Create(Daily);
            DateTime first = DateTime.Today.AddHours(23);
            if (first <= DateTime.Now)
                first = first.AddDays(1);
            // Omitting a UTC offset keeps the trigger at 23:00 in local time.
            trigger.StartBoundary = first.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
            trigger.DaysInterval = (short)1;
            trigger.Enabled = true;

            dynamic action = definition.Actions.Create(Execute);
            string exe = Assembly.GetEntryAssembly().Location;
            action.Path = exe;
            action.WorkingDirectory = Path.GetDirectoryName(exe);
            action.Arguments = Arguments;
            folder.RegisterTaskDefinition(TaskName, definition, task == null ? Create : Update,
                sid, null, InteractiveToken);
            return true;
        });

        private static bool WithTask(string operation, Func<dynamic, dynamic, dynamic?, string, bool> run)
        {
            try
            {
                using var identity = WindowsIdentity.GetCurrent();
                string sid = identity.User.Value;
                dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true));
                service.Connect();
                dynamic folder = service.GetFolder(@"\");
                dynamic? task = null;
                try
                {
                    task = folder.GetTask(TaskName);
                }
                catch (Exception ex) when (ex.HResult == unchecked((int)0x80070002))
                {
                    // The task has not been installed yet.
                }

                if (task != null)
                {
                    dynamic definition = task.Definition;
                    // The installed executable may be in a different directory.
                    if (definition.RegistrationInfo.Source != Source ||
                        !IsCurrentUser(definition.Principal.UserId, sid) ||
                        definition.Actions.Count != 1 || definition.Actions[1].Type != Execute ||
                        definition.Actions[1].Arguments != Arguments)
                        throw new InvalidOperationException("已有同名任务，无法确认它属于当前用户的休息提醒，已保留原任务。");
                }
                return run(service, folder, task, sid);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"无法{operation}计划任务 {TaskName}。{ex.Message}", ex);
            }
        }

        private static bool IsCurrentUser(string userId, string sid) =>
            !string.IsNullOrEmpty(userId) && (sid == userId ||
            (!userId.StartsWith("S-1-", StringComparison.OrdinalIgnoreCase) &&
             new NTAccount(userId).Translate(typeof(SecurityIdentifier)).Value == sid));
    }
}
