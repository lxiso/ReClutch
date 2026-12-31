using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;

namespace RePlays.Uploaders {
    public abstract class BaseUploader {
        public abstract Task<string> Upload(string id, string title, string file, string game, bool makePublic = true);

        internal class ProgressableStreamContent : HttpContent {
            /// <summary>
            /// Lets keep buffer of 20kb
            /// </summary>
            private const int defaultBufferSize = 5 * 4096;

            private HttpContent content;
            private int bufferSize;
            //private bool contentConsumed;
            private RePlays.Library.PercentSteps progress;

            public ProgressableStreamContent(HttpContent content, Action<int> progress) : this(content, defaultBufferSize, progress) { }

            public ProgressableStreamContent(HttpContent content, int bufferSize, Action<int> progress) {
                if (content == null) {
                    throw new ArgumentNullException("content");
                }
                if (bufferSize <= 0) {
                    throw new ArgumentOutOfRangeException("bufferSize");
                }

                this.content = content;
                this.bufferSize = bufferSize;
                this.progress = new RePlays.Library.PercentSteps(progress);

                foreach (var h in content.Headers) {
                    this.Headers.Add(h.Key, h.Value);
                }
            }

            protected override Task SerializeToStreamAsync(Stream stream, TransportContext context) {
                return Task.Run(async () => {
                    var buffer = new Byte[this.bufferSize];
                    long size;
                    TryComputeLength(out size);
                    long uploaded = 0;


                    using (var sinput = await content.ReadAsStreamAsync()) {
                        while (true) {
                            var length = sinput.Read(buffer, 0, buffer.Length);
                            if (length <= 0) break;

                            //downloader.Uploaded = uploaded += length;
                            uploaded += length;
                            progress.Report(uploaded, size);

                            //System.Diagnostics.Debug.WriteLine($"Bytes sent {uploaded} of {size}");

                            stream.Write(buffer, 0, length);
                            stream.Flush();
                        }
                    }
                    stream.Flush();
                });
            }

            protected override bool TryComputeLength(out long length) {
                length = content.Headers.ContentLength.GetValueOrDefault();
                return true;
            }

            protected override void Dispose(bool disposing) {
                if (disposing) {
                    content.Dispose();
                }
                base.Dispose(disposing);
            }
        }
    }
}