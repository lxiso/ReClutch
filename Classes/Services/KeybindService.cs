using RePlays.Utils;
using SharpHook;
using SharpHook.Data;
using SharpHook.Providers;
using RePlays.Capture;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace RePlays.Services {
    public static class KeybindService {
        private static readonly HashSet<string> pressedKeys = [];
        private static readonly HashSet<string> cachePressedKeys = [];
        static SimpleGlobalHook globalHook;
        // what the hook that runs listens to, and whether it is in place yet
        static volatile GlobalHookType hookType;
        static volatile TaskCompletionSource hookReady;
        static volatile bool stopRequested, stopped;
        static readonly SemaphoreSlim switching = new(1, 1);

        private static volatile string editId;
        public static string EditId {
            get => editId;
            internal set {
                editId = value;
                RefreshHook();
            }
        }

        // false when the hook could not start (a Wayland session, or no permission to read the input):
        // the settings page says so instead of showing shortcuts that never fire
        public static bool HookRunning { get; private set; }
        public static string HookError { get; private set; }

        public static void Start() {
            Logger.WriteLine("Starting KeybindService...");

            //Create keybinds
            HotkeyRegistry.Reload();

            //Create hook
            try {
                UioHookProvider.Instance.KeyTypedEnabled = false;
                globalHook = new SimpleGlobalHook(UioHookProvider.Instance);
                globalHook.KeyPressed += OnKeyPressed;
                globalHook.KeyReleased += OnKeyReleased;
                globalHook.MousePressed += OnMousePressed;
                globalHook.MouseReleased += OnMouseReleased;
                globalHook.HookEnabled += (_, _) => hookReady?.TrySetResult();
                HookRunning = true;
                new Thread(RunHook) { IsBackground = true, Name = "Global hook runs" }.Start();
            }
            catch (Exception e) {
                HookRunning = false;
                HookError = e.Message;
                Logger.WriteLine("The global keyboard hook could not start, shortcuts are unavailable: " + e.Message);
            }
        }

        // Windows waits for a mouse hook at every movement, a thousand times a second or more with a gaming mouse, before the
        // game gets it. So the mouse is only listened to while a shortcut has a button of it, or while one is being chosen
        private static GlobalHookType WantedHook() =>
            EditId != null || MouseKeys.UsedBy(HotkeyRegistry.Bindings) ? GlobalHookType.All : GlobalHookType.Keyboard;

        // runs the hook, and runs it again with what is wanted then each time RefreshHook stops it. RunAsync is not used
        // because it says that it ended before it has cleaned up, and the clean-up would then silence the hook that was started next
        private static void RunHook() {
            try {
                do {
                    stopRequested = false;
                    hookReady = new(TaskCreationOptions.RunContinuationsAsynchronously);
                    hookType = WantedHook();
                    Logger.WriteLine($"The global hook listens to: {hookType}");
                    // each run has a thread of its own, since stopping it leaves behind a request to quit that would end the next one
                    Exception failure = null;
                    var run = new Thread(() => {
                        try { globalHook.Run(hookType); } catch (Exception e) { failure = e; }
                    }) { IsBackground = true, Name = "Global hook" };
                    run.Start();
                    run.Join();
                    if (failure != null) throw failure;
                } while (stopRequested && !stopped);
                HookRunning = false;
                if (!stopped) Logger.WriteLine("The global keyboard hook ended by itself, shortcuts are unavailable");
            }
            catch (Exception e) {
                HookRunning = false;
                HookError = e.GetBaseException().Message;
                if (!stopped) Logger.WriteLine("The global keyboard hook stopped: " + HookError);
            }
        }

        // the shortcuts changed, or one is being chosen: the hook starts or stops listening to the mouse
        internal static void RefreshHook() {
            if (!HookRunning || stopped || WantedHook() == hookType) return;
            _ = Task.Run(async () => {
                await switching.WaitAsync();
                try {
                    // a key let go while no hook runs would stay as pressed, and one still held would count as pressed again
                    for (int i = 0; i < 60 && pressedKeys.Count > 0; i++) await Task.Delay(50);
                    if (!HookRunning || stopped || WantedHook() == hookType) return;
                    var before = hookReady;
                    await before.Task.WaitAsync(TimeSpan.FromSeconds(2));
                    stopRequested = true;
                    globalHook.Stop();
                    for (int i = 0; i < 40 && ReferenceEquals(hookReady, before) && HookRunning; i++) await Task.Delay(50);
                }
                catch (Exception e) {
                    Logger.WriteLine("The global hook could not be changed: " + e.Message);
                }
                finally {
                    switching.Release();
                }
            });
        }

        private static void OnKeyPressed(object? sender, KeyboardHookEventArgs e) {
            OnInputPressed(GetKeyName(e.Data.KeyCode));
        }

        private static void OnKeyReleased(object? sender, KeyboardHookEventArgs e) {
            OnInputReleased(GetKeyName(e.Data.KeyCode));
        }

        private static void OnMousePressed(object? sender, MouseHookEventArgs e) {
            string name = GetMouseButtonName(e.Data.Button);
            if (name != null) OnInputPressed(name);
        }

        private static void OnMouseReleased(object? sender, MouseHookEventArgs e) {
            string name = GetMouseButtonName(e.Data.Button);
            if (name != null) OnInputReleased(name);
        }

        private static string GetKeyName(KeyCode keyCode) {
            // Strip the "Vc" prefix; this is the format stored in user settings.
            return keyCode.ToString()[2..];
        }

        private static string GetMouseButtonName(MouseButton button) {
            return button switch {
                MouseButton.Button2 => "MouseRight",
                MouseButton.Button3 => "MouseMiddle",
                MouseButton.Button4 => "Mouse4",
                MouseButton.Button5 => "Mouse5",
                _ => null,
            };
        }

        private static void OnInputPressed(string keyCode) {
            bool isNew = pressedKeys.Add(keyCode);
            if (EditId == null) {
                // the most specific chord that this press completes fires, and only that one (F9 does not
                // also fire when Ctrl+F9 is pressed). A key that is held and repeats does not fire again
                if (isNew) {
                    foreach (var binding in HotkeyRegistry.Matching(pressedKeys, keyCode)) {
                        var action = HotkeyRegistry.ActionFor(binding.Id);
                        if (action == null) continue;
                        Logger.WriteLine($"Key: [{string.Join(",", binding.Keys)}], Action: [{binding.Id}]");
                        try {
                            action.Action();
                        }
                        catch (Exception e) {
                            Logger.WriteLine($"The action {binding.Id} failed: {e}");
                        }
                    }
                }
            }
            else {
                if (!pressedKeys.SetEquals(cachePressedKeys)) {
                    Logger.WriteLine($"KeysDown: [{string.Join(",", pressedKeys)}]");
                }
            }
            cachePressedKeys.Add(keyCode);
        }

        private static void OnInputReleased(string keyCode) {
            if (EditId != null) {
                string editing = EditId;
                EditId = null;
                Logger.WriteLine($"Exiting keybind edit mode.");
                if (HotkeyRegistry.ApplyEdit(editing, pressedKeys.ToArray())) {
                    WebMessage.SendMessage(Functions.GetUserSettings());
                }
                else {
                    // refused: the interface shows what is saved again
                    WebMessage.SendMessage(Functions.GetUserSettings());
                }
            }
            pressedKeys.Remove(keyCode);
            cachePressedKeys.Remove(keyCode);
        }

        public static void Stop() {
            Logger.WriteLine("Stopping KeybindService...");

            stopped = true;
            if (globalHook == null) return;
            globalHook.KeyPressed -= OnKeyPressed;
            globalHook.KeyReleased -= OnKeyReleased;
            globalHook.MousePressed -= OnMousePressed;
            globalHook.MouseReleased -= OnMouseReleased;
            globalHook.Dispose();
        }
    }
}