/*
	This file is part of HnD.
	HnD is (c) 2002-2020 Solutions Design.
    http://www.llblgen.com
	http://www.sd.nl

	HnD is free software; you can redistribute it and/or modify
	it under the terms of version 2 of the GNU General Public License as published by
	the Free Software Foundation.

	HnD is distributed in the hope that it will be useful,
	but WITHOUT ANY WARRANTY; without even the implied warranty of
	MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
	GNU General Public License for more details.

	You should have received a copy of the GNU General Public License
	along with HnD, please see the LICENSE.txt file; if not, write to the Free Software
	Foundation, Inc., 51 Franklin St, Fifth Floor, Boston, MA  02110-1301  USA
*/

using System;
using System.Threading;
using Microsoft.Extensions.Caching.Memory;
using SD.HnD.BL;

namespace SD.HnD.Gui
{
	/// <summary>
	/// Set of extension methods on IMemoryCache which keep track of the failed login attempts per nickname, so the number of passwords that can be tried
	/// for a single account is limited, also when the attempts come from many different IP addresses.
	/// </summary>
	/// <remarks>The counters are kept in memory, so they're reset when the application restarts.</remarks>
	public static class LoginThrottler
	{
		#region Members
		/// <summary>
		/// The number of failed login attempts for a nickname after which further attempts are refused until the window has passed.
		/// </summary>
		private static readonly int MaxNumberOfFailedAttempts = 10;
		/// <summary>
		/// The time window in which failed attempts for a nickname are counted. It starts at the first failed attempt.
		/// </summary>
		private static readonly TimeSpan FailedAttemptsWindow = TimeSpan.FromMinutes(15);
		#endregion

		#region Contained classes
		/// <summary>
		/// Simple thread-safe counter which is stored in the cache per nickname.
		/// </summary>
		private class FailedLoginAttemptsCounter
		{
			#region Members
			private int _numberOfFailedAttempts;
			#endregion

			public void Increment()
			{
				Interlocked.Increment(ref _numberOfFailedAttempts);
			}


			public int NumberOfFailedAttempts => Volatile.Read(ref _numberOfFailedAttempts);
		}
		#endregion


		/// <summary>
		/// Checks whether login attempts for the nickname specified are currently refused because there were too many failed attempts.
		/// </summary>
		/// <param name="cache">The cache object this methods works on</param>
		/// <param name="nickName">The nickname specified in the login form.</param>
		/// <returns>true if the login attempt has to be refused, false otherwise</returns>
		public static bool IsLoginBlockedForNickName(this IMemoryCache cache, string nickName)
		{
			var counter = cache.Get<FailedLoginAttemptsCounter>(ProduceCacheKey(nickName));
			return counter != null && counter.NumberOfFailedAttempts >= MaxNumberOfFailedAttempts;
		}


		/// <summary>
		/// Registers a failed login attempt for the nickname specified.
		/// </summary>
		/// <param name="cache">The cache object this methods works on</param>
		/// <param name="nickName">The nickname specified in the login form.</param>
		public static void RegisterFailedLoginAttempt(this IMemoryCache cache, string nickName)
		{
			var counter = cache.GetOrCreate(ProduceCacheKey(nickName), e =>
																	   {
																		   e.AbsoluteExpirationRelativeToNow = FailedAttemptsWindow;
																		   return new FailedLoginAttemptsCounter();
																	   });
			counter.Increment();
		}


		/// <summary>
		/// Removes the failed login attempts registered for the nickname specified, e.g. after a successful login.
		/// </summary>
		/// <param name="cache">The cache object this methods works on</param>
		/// <param name="nickName">The nickname specified in the login form.</param>
		public static void ClearFailedLoginAttempts(this IMemoryCache cache, string nickName)
		{
			cache.Remove(ProduceCacheKey(nickName));
		}


		private static string ProduceCacheKey(string nickName)
		{
			// nicknames are compared case insensitively in the database, so the key has to be too.
			return CacheManager.ProduceCacheKey(CacheKeys.FailedLoginAttempts, (nickName ?? string.Empty).ToLowerInvariant());
		}
	}
}
