using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace ReversiWpf
{
	/// <summary>Fetches release metadata and downloads update files without UI dependencies.</summary>
	public sealed class ReversiUpdateClient : IDisposable
	{
		private readonly HttpClient client;
		private readonly TimeSpan fetchTimeout;
		private readonly TimeSpan downloadIdleTimeout;
		private readonly TimeSpan headerTimeout;

		/// <summary>Creates an update client using the supplied transport and timeout policy.</summary>
		public ReversiUpdateClient(HttpMessageHandler handler = null, TimeSpan? fetchTimeout = null,
			TimeSpan? downloadIdleTimeout = null, TimeSpan? headerTimeout = null)
		{
			client = new HttpClient(handler ?? new HttpClientHandler(), true) { Timeout = Timeout.InfiniteTimeSpan };
			this.fetchTimeout = fetchTimeout ?? TimeSpan.FromSeconds(15);
			this.downloadIdleTimeout = downloadIdleTimeout ?? TimeSpan.FromSeconds(30);
			this.headerTimeout = headerTimeout ?? TimeSpan.FromSeconds(30);
		}

		/// <summary>Fetches UTF-8 response content from a URL.</summary>
		public string fetch(string url) => Task.Run(async () =>
		{
			using (var timeout = new CancellationTokenSource(fetchTimeout))
			using (var request = new HttpRequestMessage(HttpMethod.Get, url))
			{
				request.Headers.UserAgent.ParseAdd("ReversiWpf");
				request.Headers.Accept.ParseAdd("application/vnd.github+json");
				using (var response = await client.SendAsync(request, HttpCompletionOption.ResponseContentRead, timeout.Token).ConfigureAwait(false))
				{
					response.EnsureSuccessStatusCode();
					return await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
				}
			}
		}).GetAwaiter().GetResult();

		/// <summary>Downloads a response to a file, timing out after a period without received data.</summary>
		public void download(string url, string path) => Task.Run(async () =>
		{
			using (var headerCancellation = new CancellationTokenSource(headerTimeout))
			using (var request = new HttpRequestMessage(HttpMethod.Get, url))
			{
				request.Headers.UserAgent.ParseAdd("ReversiWpf");
				using (var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, headerCancellation.Token).ConfigureAwait(false))
				{
					response.EnsureSuccessStatusCode();
					using (var input = await response.Content.ReadAsStreamAsync(headerCancellation.Token).ConfigureAwait(false))
					using (var output = File.Create(path))
					{
						var buffer = new byte[81920];
						while (true)
						{
							using (var idle = new CancellationTokenSource(downloadIdleTimeout))
							{
								var count = await input.ReadAsync(buffer, 0, buffer.Length, idle.Token).ConfigureAwait(false);
								if (count == 0) break;
								await output.WriteAsync(buffer, 0, count).ConfigureAwait(false);
							}
						}
					}
				}
			}
		}).GetAwaiter().GetResult();

		/// <inheritdoc />
		public void Dispose() => client.Dispose();
	}
}
