using RePlays.Capture;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace RePlays.Tests {
    public class CaptureSizeTests {
        static readonly FrameSize Small = new(1280, 720), Full = new(1920, 1080);

        // the readings in order, the last one repeated
        static async Task<(bool Changed, int Waits)> Look(FrameSize opened, bool accepted, params FrameSize[] readings) {
            var left = new Queue<FrameSize>(readings);
            int waits = 0;
            bool changed = await CaptureSize.ChangedAsync(opened, () => left.Count > 1 ? left.Dequeue() : left.Peek(), _ => accepted, _ => {
                waits++;
                return Task.CompletedTask;
            });
            return (changed, waits);
        }

        [Fact]
        public async Task The_same_size_is_no_change_and_costs_no_wait() => Assert.Equal((false, 0), await Look(Small, true, Small));

        [Fact]
        public async Task A_game_that_opened_small_and_went_to_full_screen_changed() => Assert.True((await Look(Small, true, Full)).Changed);

        [Fact]
        public async Task A_window_that_is_still_changing_is_waited_for() =>
            Assert.Equal((true, 3), await Look(Small, true, new(1400, 800), new(1700, 950), Full, Full));

        [Fact]
        public async Task A_window_that_came_back_to_its_size_did_not_change() => Assert.False((await Look(Small, true, Full, Small, Small)).Changed);

        [Fact]
        public async Task A_window_that_never_settles_is_not_waited_for_without_end() {
            var sizes = Enumerable.Range(0, 200).Select(i => new FrameSize(1300 + i, 800)).ToArray();
            Assert.Equal((true, 10), await Look(Small, true, sizes));
        }

        [Theory]
        [InlineData(0, 0)] // closed
        [InlineData(1, 1)] // minimized
        [InlineData(400, 300)] // a splash screen
        public async Task A_window_with_no_picture_of_the_game_is_no_change(int width, int height) =>
            Assert.False((await Look(Full, true, new FrameSize(width, height))).Changed);

        [Fact]
        public async Task A_shape_that_is_not_recorded_is_no_change() => Assert.False((await Look(Full, false, new FrameSize(1000, 900))).Changed);

        [Fact]
        public async Task The_recording_is_prepared_again_with_the_new_size() {
            var opened = new List<FrameSize>();
            var window = Small;
            bool started = await CaptureSize.PrepareAsync(3, async mayGiveUp => {
                var size = window;
                opened.Add(size);
                window = Full; // it changes while the graphics hook is waited for
                bool changed = mayGiveUp && await CaptureSize.ChangedAsync(size, () => window, _ => true, _ => Task.CompletedTask);
                return (!changed, changed);
            });
            Assert.True(started);
            Assert.Equal([Small, Full], opened);
        }

        [Fact]
        public async Task A_size_that_changes_every_time_is_recorded_anyway_in_the_end() {
            var may = new List<bool>();
            Assert.True(await CaptureSize.PrepareAsync(3, mayGiveUp => {
                may.Add(mayGiveUp);
                return Task.FromResult((!mayGiveUp, mayGiveUp));
            }));
            Assert.Equal([true, true, false], may);
        }

        [Fact]
        public async Task A_start_that_failed_for_another_reason_is_not_repeated() {
            int calls = 0;
            Assert.False(await CaptureSize.PrepareAsync(3, _ => {
                calls++;
                return Task.FromResult((false, false));
            }));
            Assert.Equal(1, calls);
        }
    }
}
