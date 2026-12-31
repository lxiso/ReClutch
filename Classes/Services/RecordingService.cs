using RePlays.Capture;
using RePlays.Highlights;
using RePlays.Recorders;
using RePlays.Utils;
using System;
using System.IO;
using System.Threading.Tasks;
using System.Timers;
using static RePlays.Identity.Texts;
using static RePlays.Utils.Functions;
using Timer = System.Timers.Timer;


namespace RePlays.Services {
    public static class RecordingService {
        public static BaseRecorder ActiveRecorder;

        private static Timer recordingTimer = new Timer(500);
        public static DateTime startTime;
        public static double lastVideoDuration = 0;
        private static Session currentSession = new(0, 0, "Game Unknown");
        public static bool IsStopping { get; internal set; }
        public static bool IsRecording { get; internal set; }
        public static bool IsPaused { get; internal set; }
        private static bool IsPreRecording { get; set; }
        private static bool IsRestarting { get; set; }
        public static bool GameInFocus { get; set; }

        public static bool RestartPending { get; set; } = false;

        const int retryInterval = 2000; // 2 second
        const int maxRetryAttempts = 20; // 30 retries

        public class Session(int pid, nint windowHandle, string gameTitle, string exe = null, bool forceDisplayCapture = false) {
            public int Pid { get; internal set; } = pid;
            public nint WindowHandle { get; internal set; } = windowHandle;
            public string GameTitle { get; internal set; } = gameTitle;
            public string Exe { get; internal set; } = exe;
            public bool ForceDisplayCapture { get; internal set; } = forceDisplayCapture;
            // only the desktop is being captured: no game, no process, no window
            public bool IsIdle { get; internal set; }
            private string _videoSavePath = "";
            public string VideoSavePath {
                get => Path.GetFullPath(_videoSavePath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                internal set => _videoSavePath = value;
            }
        }

        public static async void Start(Type type) {
            Logger.WriteLine("RecordingService starting...");
            DetectionService.Start();
            if (type == typeof(PlaysLTCRecorder)) {
                ActiveRecorder = new PlaysLTCRecorder();
                ActiveRecorder.Start();
                return;
            }

            ActiveRecorder = new LibObsRecorder();
            Logger.WriteLine("Creating a new ActiveRecorder");
            try {
                await Task.Run(() => ActiveRecorder.Start());
            }
            catch (Exception e) {
                // without the recorder the library, the player and the editor still work
                Logger.WriteLine("The recorder could not start: " + e);
                WebMessage.DisplayModal(T("The recorder could not start, so nothing is being recorded. Details were written to the logs."), T("Recording Error"), "warning");
                return;
            }
            //Update user settings
            WebMessage.SendMessage(GetUserSettings());
            await Task.Run(() => DetectionService.CheckTopLevelWindows());
            // after the games that are already running had their chance: with none of them, the desktop
            if (!IsRecording && !IsPreRecording) await StartIdleDesktopAsync();
        }

        // captures the primary monitor while no game is running, when the user asked for it. It is a real
        // session (it uses the encoder and the buffer like any other), so it only starts in the modes that
        // record by themselves. Experimental: the flag idleDesktop in captureSettings.experimental
        public static async Task StartIdleDesktopAsync() {
            var settings = SettingsService.Settings.captureSettings;
            if (!ProfileService.HasExperimental("idleDesktop") || settings.idleCapture != "desktop") return;
            // the monitor source of the desktop is the Windows one; on Linux its id is not verified
            if (!ProfileService.IsWindows) return;
            if (settings.recordingMode is not ("automatic" or "whitelist")) return;
            if (IsRecording || IsPreRecording || IsStopping) return;
            currentSession = new Session(0, 0, "Desktop", null, forceDisplayCapture: true) { IsIdle = true };
            Logger.WriteLine("Starting the desktop capture, no game is running");
            StartRecording(false);
            await Task.Delay(0);
        }

        // the game on screen changed while the recording goes on (the source was switched in place). The
        // recording keeps its file or its buffer and its start time, so the markers and the clips already
        // planned stay valid; only who the session is for changes
        public static void SwitchSession(int pid, nint windowHandle, string gameTitle, string exeFile) {
            currentSession.Pid = pid;
            currentSession.WindowHandle = windowHandle;
            currentSession.GameTitle = gameTitle;
            currentSession.Exe = exeFile;
            currentSession.IsIdle = false;
            currentSession.ForceDisplayCapture = false;
            WindowService.WatchProcessEnd(pid);
            Logger.WriteLine($"Session switched to [{pid}][{gameTitle}]");
        }

        public static void SetCurrentSession(int pid, nint windowHandle, string gameTitle, string exeFile, bool forceDisplayCapture = false, bool byShortcut = false) {
            if (!SessionGate.CanReplace(IsRecording, IsPreRecording, IsRestarting, byShortcut)) {
                Logger.WriteLine($"Cannot set current session, active recording session in progress [{currentSession.Pid}][{currentSession.GameTitle}]");
                return;
            }
            currentSession = new Session(pid, windowHandle, gameTitle, exeFile, forceDisplayCapture);
        }

        public static Session GetCurrentSession() {
            return currentSession;
        }

        private static async Task<bool> GetGoodWindowHandle() {
            // the desktop has no window to wait for
            if (currentSession.IsIdle) return true;
            int retryAttempt = 0;
            while ((DetectionService.HasBadWordInClassName(currentSession.WindowHandle) || currentSession.WindowHandle == IntPtr.Zero) && retryAttempt < maxRetryAttempts) {
                Logger.WriteLine($"Waiting to retrieve process handle... retry attempt #{retryAttempt}");
                await Task.Delay(retryInterval);
                retryAttempt++;
                // alternate on retry attempts, one or the other might get us a better handle
                currentSession.WindowHandle = WindowService.GetWindowHandleByProcessId(currentSession.Pid, retryAttempt % 2 == 1);
            }
            if (retryAttempt >= maxRetryAttempts) {
                return false;
            }
            return true;
        }

        private static bool HandleManualRecord() {
            if (WindowService.GetForegroundWindow(out int processId, out nint hwid)) {
                if (processId != 0 || hwid != 0) {
                    WindowService.GetExecutablePathFromProcessId(processId, out string executablePath);
                    if (DetectionService.AutoDetectGame(processId, executablePath, hwid, autoRecord: false)) return true;
                    // never the session that was there before: it is of another game, perhaps closed already
                    Logger.WriteLine($"The shortcut was used on a program that is not recorded: [{processId}][{executablePath}]");
                    string program = Path.GetFileNameWithoutExtension(executablePath);
                    Notify.Balloon(string.IsNullOrEmpty(program)
                        ? T("This program is not a game that can be recorded. Switch to the game and press the shortcut again.")
                        : T("{0} is not a game that can be recorded. Switch to the game and press the shortcut again.", program), T("Not recording"));
                    return false;
                }
                return false;
            }
            return false;
        }

        private static bool SetSessionDetails() {
            string dir = Path.Join(GetPlaysFolder(), "/" + MakeValidFolderNameSimple(currentSession.GameTitle) + "/");
            try {
                Directory.CreateDirectory(dir);
            }
            catch (Exception e) {
                WebMessage.DisplayModal(T("Unable to create folder {0}. Do you have permission to create it?", dir.Replace('\\', '/')), T("Recording Error"), "warning");
                Logger.WriteLine(e.ToString());
                return false;
            }
            string videoNameTimeStamp = DateTime.Now.ToString("yyyy_MM_dd_HH_mm_ss");

            FileFormat currentFileFormat = SettingsService.Settings.captureSettings.fileFormat ?? (new FileFormat("mp4", "MP4 (.mp4)", true));
            Logger.WriteLine($"Output file format: " + currentFileFormat.ToString());
            string videoPath = Path.Join(dir, videoNameTimeStamp + "-ses." + currentFileFormat.GetFileExtension());
            // two files in the same second (a restart right after a start): the recorder would write over the first one
            for (int n = 2; File.Exists(videoPath); n++) videoPath = Path.Join(dir, $"{videoNameTimeStamp}_{n}-ses.{currentFileFormat.GetFileExtension()}");
            currentSession.VideoSavePath = videoPath;
            return true;
        }

        //[STAThread]
        public static async void StartRecording(bool manual) {
            // the detection runs before the recorder is ready, and what is open by then is looked for again once it is
            if (ActiveRecorder?.Ready != true) {
                Logger.WriteLine("Cannot start recording, the recorder is not ready");
                return;
            }
            if (!transitions.TryBeginStart()) {
                if (transitions.State == RecordingState.Stopping) windowsMissed = true;
                Logger.WriteLine($"Cannot start recording, already recording [{currentSession.Pid}][{currentSession.GameTitle}]");
                return;
            }

            IsPreRecording = true;
            lostWhileStarting = null;
            bool result = false;
            try {
                result = !manual || HandleManualRecord();
                if (result) result = await GetGoodWindowHandle();
                if (result) result = SetSessionDetails();
                if (result) result = await ActiveRecorder.StartRecording();
                Logger.WriteLine("Start Success: " + result);
                if (result) OnStarted(manual);
            }
            catch (Exception e) {
                Logger.WriteLine("Could not start the recording: " + e);
            }
            // recorder failed to start properly so lets restart the currentSession Pid
            if (!result) currentSession.Pid = 0;
            transitions.EndStart(result);
            IsPreRecording = false;
            if (!result) return;

            WindowService.WatchProcessEnd(currentSession.Pid);
            // what happened while it started, when there was nothing to stop or to restart yet
            if (!GameIsRunning()) StopRecording();
            else if (lostWhileStarting is long code) OnOutputLost(code);
            else if (RestartPending) {
                RestartPending = false;
                RestartRecording();
            }
            else await FollowSizeAsync();
        }

        // a change of size between the preparation of a recording and its start is told while there is nothing to restart yet, and
        // is not told again
        private static async Task FollowSizeAsync() {
            try {
                if (!await ActiveRecorder.SizeChangedAsync() || transitions.State != RecordingState.Recording) return;
                Logger.WriteLine("The game changed its size while the recording was starting, restarting it with the new one");
                RestartRecording();
            }
            catch (Exception e) {
                Logger.WriteLine("Could not check the size of the game: " + e);
            }
        }

        private static void OnStarted(bool manual) {
            startTime = DateTime.Now;
            IsRecording = true;
            HighlightService.ResetSession();
            ClipRequestService.Reset();
            SourceSwitchService.OnSessionStarted();
            recordingTimer.Elapsed -= OnTimedEvent;
            recordingTimer.Elapsed += OnTimedEvent;
            recordingTimer.Start();

            Logger.WriteLine($"Start Recording: {currentSession.Pid}, {currentSession.GameTitle}");
            if (manual) StoppedByUser.Release(currentSession.Pid);
            GameInFocus = true;

            if (SettingsService.Settings.captureSettings.useRecordingStartSound) {
                Functions.PlaySound(Functions.GetResourcesFolder() + "start_recording.wav");
            }
        }

        // the desktop and a game whose process is not known have nothing to look at
        private static bool GameIsRunning() => currentSession.Pid == 0 || ProcessLiveness.IsRunning(currentSession.Pid);

        private static long lastGameCheck;

        private static void OnTimedEvent(object source, ElapsedEventArgs e) {
            if (IsStopping) return;
            WebMessage.DisplayToast("Recording", currentSession.GameTitle, "", "none", GetTotalRecordingTimeInSeconds());

            // the notice of Windows that a process ended can be lost, and the recording would go on without its game
            long now = Environment.TickCount64;
            if (now - lastGameCheck < 5000) return;
            lastGameCheck = now;
            if (transitions.State == RecordingState.Recording && !GameIsRunning()) {
                Logger.WriteLine("The game is no longer running, stopping the recording");
                StopRecording();
            }
        }

        public static readonly StoppedGames StoppedByUser = new();

        // the starts, stops and restarts, one at a time
        private static readonly RecordingTransitions transitions = new(e => Logger.WriteLine("The recording could not be stopped or restarted cleanly: " + e));
        // the game of this session does not start again by itself: the user stopped it, or it cannot be recorded now
        private static volatile bool holdGame;
        // a window opened while the recording was ending, and no other event will tell of it
        private static volatile bool windowsMissed;

        public static void WindowOpenedWhileStopping() => windowsMissed = true;

        public static async void StopRecording(bool user = false) {
            await StopRecordingAsync(user);
        }

        public static async Task StopRecordingAsync(bool user = false) {
            RestartPending = false;
            if (user && IsRecording) {
                Logger.WriteLine("User-initiated stop recording.");
                holdGame = true;
            }
            if (!await transitions.StopAsync(EndRecordingAsync)) {
                holdGame = false;
                Logger.WriteLine("Cannot stop recording, no recording in progress");
            }
        }

        // long enough for the clips that wait to be cut and for the file to close, and not for a recorder that hangs
        private static readonly TimeSpan exitLimit = TimeSpan.FromSeconds(30);

        public static bool IsBusy => transitions.State != RecordingState.Idle;

        // before the process ends (the tray, an update, Windows shutting down): the bookmarks, the stats of the game and the clips
        // that wait are written when a recording ends, and would be lost with it
        public static async Task EndBeforeExitAsync() {
            if (IsBusy) Logger.WriteLine("The application is closing, ending the recording first");
            if (!await transitions.CloseAsync(EndRecordingAsync, exitLimit)) Logger.WriteLine("The recording did not end in time, closing anyway");
        }

        public static void ExitCancelled() => transitions.Reopen();

        // closes what is open and ends the session. On the thread pool: a stop can be asked for from a thread of libobs, which
        // cannot wait for itself
        private static Task EndRecordingAsync() => Task.Run(async () => {
            IsStopping = true;
            bool hold = false;
            try {
                // a replay buffer recording writes no file when it stops, so the auto clips that are
                // still waiting for their window (the game closed, or the user stopped) are saved first
                await HighlightService.FlushAsync(holdGame ? FlushReason.Stopped : FlushReason.GameClosed);

                bool error = await ActiveRecorder.StopRecording();
                if (error) Logger.WriteLine("Warning: ActiveRecorder did not successfully stopped recording!");
            }
            finally {
                recordingTimer.Elapsed -= OnTimedEvent;
                recordingTimer.Stop();
                Logger.WriteLine($"Stop Recording: {currentSession.Pid}, {currentSession.GameTitle}");
                // before IsRecording changes: from there on an event of the window could start it again
                hold = holdGame;
                holdGame = false;
                if (hold) StoppedByUser.Stop(currentSession.Pid, currentSession.Exe);
                currentSession.Pid = 0;
                WebMessage.DestroyToast("Recording");
                IsRecording = false;
                IsStopping = false;
                SourceSwitchService.OnSessionEnded();
                HighlightService.EndSession();
            }
            _ = AfterRecordingAsync();
        });

        // apart from the stop, so that a game that opens now does not wait for the cleanup of the disk
        private static async Task AfterRecordingAsync() {
            // the application is leaving, and it does the same when it opens
            if (transitions.Closed) return;
            try {
                await Task.Delay(500);
                if (windowsMissed) {
                    windowsMissed = false;
                    DetectionService.CheckTopLevelWindows();
                }
                StorageService.ManageStorage();
            }
            catch (Exception e) {
                Logger.WriteLine("Failed after the end of a recording: " + e);
            }
        }

        public static async void RestartRecording() {
            RestartPending = false;
            if (!IsRecording) {
                Logger.WriteLine("Cannot restart recording, no recording in progress");
                return;
            }
            // off the thread of libobs that found the new size
            bool restarted = await Task.Run(() => transitions.RestartAsync(
                async () => {
                    IsRestarting = true;
                    // the new file measures its time from a new startTime, so what is waiting is saved before
                    await HighlightService.FlushAsync(FlushReason.Restart);
                    return !await ActiveRecorder.StopRecording();
                },
                async () => {
                    lostWhileStarting = null;
                    if (!SetSessionDetails() || !await ActiveRecorder.StartRecording()) return false;
                    // The restart writes to a new video file, so timestamps (bookmarks, toast
                    // timer) must be measured from now - not from the original session start.
                    startTime = DateTime.Now;
                    HighlightService.ResetSession();
                    return true;
                },
                () => {
                    IsRestarting = false;
                    return EndRecordingAsync();
                }));
            IsRestarting = false;
            Logger.WriteLine(restarted ? "Recording restart successful" : "The recording was not restarted");
            if (!restarted) return;
            if (lostWhileStarting is long code) OnOutputLost(code);
            else await FollowSizeAsync();
        }

        private static DateTime? lastLost;
        // the code (a long) of an output that ended before the start was complete
        private static volatile object lostWhileStarting;

        // the output ended and nobody asked it to: from here on nothing is being recorded, whatever the window says
        public static void OnOutputLost(long code) {
            var state = transitions.State;
            if (state is RecordingState.Starting or RecordingState.Restarting) {
                lostWhileStarting = code;
                return;
            }
            lostWhileStarting = null;
            if (state != RecordingState.Recording) return;

            string path = currentSession.VideoSavePath;
            long? free = null;
            try {
                free = new DriveInfo(Path.GetPathRoot(path)).AvailableFreeSpace;
            }
            catch (Exception e) {
                Logger.WriteLine("Could not read the free disk space: " + e.Message);
            }
            var action = LostOutputPolicy.Decide(code, free, DateTime.Now - lastLost);
            lastLost = DateTime.Now;
            Logger.WriteLine($"The recording ended by itself (code {code}, {free} bytes free): {action}");
            if (action == LostOutputAction.Restart) {
                RestartRecording();
                return;
            }
            string message = action == LostOutputAction.StopDiskFull
                ? T("No space left on drive {0}:. Free up some space by deleting files you do not need.", path[..1])
                : T("The recording stopped because of an error. What was recorded until then was kept. Details were written to the logs.");
            string title = action == LostOutputAction.StopDiskFull ? T("Unable to save video") : T("Recording Error");
            // the game is on screen, so the window is probably not
            Notify.TryBalloon(title, message);
            WebMessage.DisplayModal(message, title, "warning");
            holdGame = true;
            StopRecording();
        }

        public static void LostFocus() {
            GameInFocus = false;
            ActiveRecorder.LostFocus();
        }

        public static void GainedFocus() {
            GameInFocus = true;
            ActiveRecorder.GainedFocus();
        }

        public static int GetTotalRecordingTimeInSeconds() {
            return (int)(DateTime.Now - startTime).TotalSeconds;
        }
        public static double GetTotalRecordingTimeInSecondsWithDecimals(DateTime? dateTime = null) {
            if (dateTime == null) dateTime = DateTime.Now;

            return (dateTime.Value - startTime).TotalMilliseconds / 1000;
        }
    }
}