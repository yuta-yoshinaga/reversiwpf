using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace ReversiWpf.Tests
{
	public class ReversiUpdateClientTest
	{
		private sealed class Handler : HttpMessageHandler
		{
			private readonly Func<HttpRequestMessage, HttpResponseMessage> response;
			public HttpRequestMessage Request { get; private set; }
			public Handler(Func<HttpRequestMessage, HttpResponseMessage> response) => this.response = response;
			protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
			{
				Request = request;
				return Task.FromResult(response(request));
			}
		}

		private sealed class SlowStream : Stream
		{
			private readonly byte[] bytes;
			private readonly TimeSpan delay;
			private readonly bool stalls;
			private int position;
			public SlowStream(byte[] bytes, TimeSpan delay, bool stalls = false) { this.bytes = bytes; this.delay = delay; this.stalls = stalls; }
			public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
			{
				await Task.Delay(delay, cancellationToken);
				if (stalls && position == bytes.Length) await Task.Delay(Timeout.Infinite, cancellationToken);
				if (position == bytes.Length) return 0;
				var n = Math.Min(Math.Min(count, bytes.Length - position), 1);
				Array.Copy(bytes, position, buffer, offset, n); position += n; return n;
			}
			public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => false;
			public override long Length => bytes.Length; public override long Position { get => position; set => throw new NotSupportedException(); }
			public override void Flush() { } public override int Read(byte[] b, int o, int c) => throw new NotSupportedException();
			public override long Seek(long o, SeekOrigin so) => throw new NotSupportedException(); public override void SetLength(long v) => throw new NotSupportedException();
			public override void Write(byte[] b, int o, int c) => throw new NotSupportedException();
		}

		private static HttpResponseMessage Reply(HttpStatusCode status, HttpContent content) => new HttpResponseMessage(status) { Content = content };

		[Fact]
		public void FetchReturnsBodyAndSendsHeaders()
		{
			var handler = new Handler(_ => Reply(HttpStatusCode.OK, new StringContent("release")));
			using var client = new ReversiUpdateClient(handler);
			Assert.Equal("release", client.fetch("https://example.test/release"));
			Assert.Equal("ReversiWpf", handler.Request.Headers.UserAgent.ToString());
			Assert.Equal("application/vnd.github+json", handler.Request.Headers.Accept.ToString());
		}

		[Fact]
		public void FetchRejectsNotFound()
		{
			using var client = new ReversiUpdateClient(new Handler(_ => Reply(HttpStatusCode.NotFound, new StringContent("missing"))));
			Assert.Throws<HttpRequestException>(() => client.fetch("https://example.test/missing"));
		}

		[Fact]
		public void FetchTimesOut()
		{
			var handler = new Handler(_ => Reply(HttpStatusCode.OK, new StreamContent(new SlowStream(new byte[] { 7 }, TimeSpan.Zero, true))));
			using var client = new ReversiUpdateClient(handler, TimeSpan.FromMilliseconds(30));
			Assert.ThrowsAny<OperationCanceledException>(() => client.fetch("https://example.test/slow"));
		}

		[Fact]
		public void DownloadWritesBodyAndOnlyUserAgent()
		{
			var handler = new Handler(_ => Reply(HttpStatusCode.OK, new StreamContent(new MemoryStream(new byte[] { 1, 2, 3 }))));
			var path = Path.GetTempFileName();
			try
			{
				using var client = new ReversiUpdateClient(handler);
				client.download("https://example.test/file", path);
				Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(path));
				Assert.Equal("ReversiWpf", handler.Request.Headers.UserAgent.ToString());
				Assert.Empty(handler.Request.Headers.Accept);
			}
			finally { File.Delete(path); }
		}

		[Fact]
		public void DownloadTimesOutWhenResponseStalls()
		{
			var handler = new Handler(_ => Reply(HttpStatusCode.OK, new StreamContent(new SlowStream(new byte[] { 7 }, TimeSpan.Zero, true))));
			var path = Path.GetTempFileName();
			try
			{
				using var client = new ReversiUpdateClient(handler, downloadIdleTimeout: TimeSpan.FromMilliseconds(200));
				Assert.ThrowsAny<OperationCanceledException>(() => client.download("https://example.test/stall", path));
			}
			finally { File.Delete(path); }
		}

		[Fact]
		public void DownloadMayExceedTotalTimeWhileDataKeepsArriving()
		{
			var handler = new Handler(_ => Reply(HttpStatusCode.OK, new StreamContent(new SlowStream(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 }, TimeSpan.FromMilliseconds(50)))));
			var path = Path.GetTempFileName();
			try
			{
				using var client = new ReversiUpdateClient(handler, downloadIdleTimeout: TimeSpan.FromMilliseconds(500));
				var stopwatch = System.Diagnostics.Stopwatch.StartNew();
				client.download("https://example.test/slow-file", path);
				stopwatch.Stop();
				Assert.True(stopwatch.Elapsed > TimeSpan.FromMilliseconds(500));
				Assert.Equal(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 }, File.ReadAllBytes(path));
			}
			finally { File.Delete(path); }
		}
	}
}
