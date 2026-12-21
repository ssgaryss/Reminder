using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Principal;

namespace RestReminder
{
    internal static class Schedule
    {
        internal const string TaskName = "RestReminder.Desktop";
        private const string LegacyDaily = "RestReminder.2300", LegacyActivity = "RestReminder.Activity";
        private const string SourceSuffix = "/{5664E798-BE57-4C48-88C1-D45D9E8BCF87}";
        private const string Arguments = "--background";
        private const int InteractiveToken = 3, LeastPrivilege = 0, IgnoreNew = 2;
        private const int Logon = 9, Execute = 0, Create = 2, Update = 4;
        private enum Request { Query, Enable, Disable }

        internal static bool IsEnabled() => Access(Request.Query);
        internal static void Enable() => Access(Request.Enable);
        internal static void Disable() => Access(Request.Disable);

        private static bool Access(Request request)
        {
            try
            {
                using var identity = WindowsIdentity.GetCurrent();
                string sid = identity.User?.Value ?? throw new InvalidOperationException("无法确定当前用户。");
                dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true)!)!;
                service.Connect();
                dynamic folder = service.GetFolder(@"\");
                if (request != Request.Query)
                {
                    RemoveLegacy(folder, LegacyDaily, sid);
                    RemoveLegacy(folder, LegacyActivity, sid);
                }

                dynamic? task = Find(folder, TaskName);
                if (task is not null && !IsOwned(task, TaskName, sid))
                    throw new InvalidOperationException("同名任务不属于当前用户的桌面提醒，已保留原任务。");

                if (request == Request.Query)
                {
                    if (task is null) return false;
                    dynamic definition = task.Definition;
                    dynamic triggers = definition.Triggers;
                    return task.Enabled && triggers.Count == 1 && triggers[1].Type == Logon &&
                        triggers[1].Enabled && IsCurrentUser(triggers[1].UserId, sid) &&
                        File.Exists((string)definition.Actions[1].Path);
                }

                if (request == Request.Disable)
                {
                    if (task is not null) folder.DeleteTask(TaskName, 0);
                    return false;
                }

                Register(service, folder, sid, task is null ? Create : Update);
                return true;
            }
            catch (Exception ex)
            {
                string operation = request == Request.Query ? "查询" : request == Request.Enable ? "开启" : "关闭";
                throw new InvalidOperationException($"无法{operation}桌面提醒的登录启动。{ex.Message}", ex);
            }
        }

        private static void Register(dynamic service, dynamic folder, string sid, int flags)
        {
            dynamic definition = service.NewTask(0);
            definition.RegistrationInfo.Source = TaskName + SourceSuffix;
            definition.RegistrationInfo.Description = "当前用户登录时启动桌面宠物和提醒。";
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
            settings.ExecutionTimeLimit = "PT0S";

            dynamic trigger = definition.Triggers.Create(Logon);
            trigger.UserId = sid;
            trigger.ExecutionTimeLimit = "PT0S";
            trigger.Enabled = true;

            string exe = Assembly.GetEntryAssembly()?.Location ??
                throw new InvalidOperationException("无法获取提醒程序路径。");
            dynamic action = definition.Actions.Create(Execute);
            action.Path = exe;
            action.WorkingDirectory = Path.GetDirectoryName(exe);
            action.Arguments = Arguments;
            folder.RegisterTaskDefinition(TaskName, definition, flags, sid, null, InteractiveToken);
        }

        private static dynamic? Find(dynamic folder, string name)
        {
            try { return folder.GetTask(name); }
            catch (Exception ex) when (ex.HResult == unchecked((int)0x80070002))
            {
                return null;
            }
        }

        private static void RemoveLegacy(dynamic folder, string name, string sid)
        {
            // Disabled tasks still require migration. Leave unrelated namesakes alone.
            dynamic? task = Find(folder, name);
            if (task is not null && IsOwned(task, name, sid))
                folder.DeleteTask(name, 0);
        }

        private static bool IsOwned(dynamic task, string name, string sid)
        {
            dynamic definition = task.Definition;
            if (definition.RegistrationInfo.Source != name + SourceSuffix ||
                !IsCurrentUser(definition.Principal.UserId, sid) || definition.Actions.Count != 1)
                return false;

            dynamic action = definition.Actions[1];
            if (action.Type != Execute) return false;
            string? args = action.Arguments;
            if (name == TaskName) return args == Arguments;

            // Earlier releases can be installed elsewhere, or already uninstalled.
            if (!string.Equals(Path.GetFileName((string)action.Path), "RestReminder.exe", StringComparison.OrdinalIgnoreCase))
                return false;
            if (name == LegacyDaily) return args == "--scheduled";
            const string prefix = "--activity ";
            return name == LegacyActivity && args != null && args.StartsWith(prefix, StringComparison.Ordinal) &&
                int.TryParse(args.Substring(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture,
                    out int minutes) && minutes > 0;
        }

        private static bool IsCurrentUser(string? userId, string sid)
        {
            if (string.IsNullOrEmpty(userId)) return false;
            if (userId!.StartsWith("S-1-", StringComparison.OrdinalIgnoreCase))
                return string.Equals(userId, sid, StringComparison.OrdinalIgnoreCase);
            try { return new NTAccount(userId).Translate(typeof(SecurityIdentifier)).Value == sid; }
            catch (IdentityNotMappedException) { return false; }
        }
    }
}
