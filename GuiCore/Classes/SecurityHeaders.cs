/*
	This file is part of HnD.
	HnD is (c) 2002-2020 Solutions Design.
	https://www.llblgen.com
	https://www.sd.nl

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

using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace SD.HnD.Gui.Classes
{
	/// <summary>
	/// Middleware which adds security related headers to every response.
	/// </summary>
	public class SecurityHeaders
	{
		#region Members
		private readonly RequestDelegate _next;
		/// <summary>
		/// The content security policy. Scripts and styles are only loaded from the site itself and the CDNs used by the views. Inline scripts are
		/// still allowed, as the views use inline script blocks and event handlers. Images can come from any https url, as messages can embed images.
		/// </summary>
		private static readonly string ContentSecurityPolicy = string.Join("; ",
																		   "default-src 'self'",
																		   "script-src 'self' 'unsafe-inline' https://ajax.aspnetcdn.com https://cdnjs.cloudflare.com",
																		   "style-src 'self' 'unsafe-inline' https://cdnjs.cloudflare.com https://fonts.googleapis.com",
																		   "font-src 'self' data: https://cdnjs.cloudflare.com https://fonts.gstatic.com",
																		   "img-src 'self' data: https:",
																		   "connect-src 'self'",
																		   "object-src 'none'",
																		   "base-uri 'self'",
																		   "form-action 'self'",
																		   "frame-ancestors 'self'");
		#endregion


		public SecurityHeaders(RequestDelegate next)
		{
			_next = next;
		}


		public async Task Invoke(HttpContext context)
		{
			context.Response.OnStarting(() =>
										{
											var headers = context.Response.Headers;
											headers["Content-Security-Policy"] = ContentSecurityPolicy;
											headers["X-Content-Type-Options"] = "nosniff";
											headers["X-Frame-Options"] = "SAMEORIGIN";
											headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
											return Task.CompletedTask;
										});
			await _next.Invoke(context);
		}
	}
}
