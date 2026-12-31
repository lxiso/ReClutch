using RePlays.Highlights;
using System.Threading.Tasks;

namespace RePlays.Recorders {
    public abstract class BaseRecorder {
        public abstract void Start();
        // false until Start has finished: nothing can be recorded before
        public virtual bool Ready => true;
        public abstract Task<bool> StartRecording();
        public abstract Task<bool> StopRecording();
        // whether the window of the game has another size than the one the open recording was made with
        public virtual Task<bool> SizeChangedAsync() => Task.FromResult(false);
        public abstract void LostFocus();
        public abstract void GainedFocus();
        public abstract bool? TrySaveReplayBufferAndBookmarks();
        // recorders without a replay buffer cannot make auto clips
        public virtual Task<ReplaySaveResult> SaveReplayBufferAsync() {
            return Task.FromResult(ReplaySaveResult.Fail("this recorder has no replay buffer"));
        }
    }
}