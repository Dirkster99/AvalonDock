using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace AvalonDock.DevFlowIntegrationTests;

/// <summary>
/// Kills a process and its descendants without <c>Process.Kill(entireProcessTree: true)</c> on macOS and Linux.
/// </summary>
/// <remarks>
/// On Unix, .NET's tree kill stops (SIGSTOP) each process before killing it. On GitHub's hosted macOS arm64
/// runners every step shares one process group with the runner itself, and that stop makes the kernel send the
/// orphaned process group signals (SIGHUP, SIGCONT) to the whole group: the runner dies, and the job ends as
/// "The hosted runner lost communication with the server", with no log and no artifacts
/// (actions/runner-images#14833, dotnet/runtime#131944; fixed in .NET 11, not in 10). Taking a snapshot of the
/// descendants and sending each a plain SIGKILL never stops anything, so it cannot trigger that.
/// </remarks>
internal static class ProcessTree
{
	internal static void Kill(Process process)
	{
		if (OperatingSystem.IsWindows())
		{
			process.Kill(entireProcessTree: true);
			return;
		}

		int root = process.Id;
		List<int> descendants = Descendants(root);

		// The root first, so it cannot start anything new; then everything it had started.
		process.Kill();
		foreach (int pid in descendants)
		{
			try
			{
				using Process child = Process.GetProcessById(pid);
				child.Kill();
			}
			catch
			{
				// Already gone.
			}
		}
	}

	/// <summary>Every process below <paramref name="root"/>, from one <c>ps</c> snapshot.</summary>
	private static List<int> Descendants(int root)
	{
		var children = new Dictionary<int, List<int>>();
		try
		{
			var startInfo = new ProcessStartInfo("ps")
			{
				UseShellExecute = false,
				RedirectStandardOutput = true,
				RedirectStandardError = true,
			};
			startInfo.ArgumentList.Add("-Ao");
			startInfo.ArgumentList.Add("pid=,ppid=");
			using Process ps = Process.Start(startInfo);
			string output = ps?.StandardOutput.ReadToEnd() ?? string.Empty;
			ps?.WaitForExit(10_000);

			foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
			{
				string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
				if (parts.Length == 2 && int.TryParse(parts[0], out int pid) && int.TryParse(parts[1], out int ppid))
				{
					if (!children.TryGetValue(ppid, out List<int> list))
					{
						children[ppid] = list = new List<int>();
					}

					list.Add(pid);
				}
			}
		}
		catch (Exception ex)
		{
			Console.Error.WriteLine($"[process-tree] could not list the descendants of {root}: {ex.Message}");
		}

		var result = new List<int>();
		var pending = new Stack<int>(children.TryGetValue(root, out List<int> first) ? first : Enumerable.Empty<int>());
		while (pending.Count > 0)
		{
			int pid = pending.Pop();
			result.Add(pid);
			if (children.TryGetValue(pid, out List<int> next))
			{
				foreach (int child in next)
				{
					pending.Push(child);
				}
			}
		}

		return result;
	}
}
