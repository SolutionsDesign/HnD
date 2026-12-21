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

using System;
using System.Security.Cryptography;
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
		/// The key under which the nonce for the current request is stored in HttpContext.Items.
		/// </summary>
		internal const string CspNonceItemKey = "HnD:CspNonce";
		/// <summary>
		/// The script-src directive without the nonce. Scripts are only loaded from the site itself and the CDNs used by the views. Inline scripts
		/// only run if they carry the nonce of the request, so script which ends up in a page through e.g. message text won't run.
		/// </summary>
		private const string ScriptSourcePrefix = "script-src 'self' https://ajax.aspnetcdn.com https://cdnjs.cloudflare.com 'nonce-";
		/// <summary>
		/// The content security policy directives other than script-src. Images can come from any https url, as messages can embed images.
		/// </summary>
		private static readonly string ContentSecurityPolicyRemainder = string.Join("; ",
																		   "default-src 'self'",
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
			// the nonce has to be known before the views are rendered, as they emit it in their inline script elements.
			var nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
			context.Items[CspNonceItemKey] = nonce;
			context.Response.OnStarting(() =>
										{
											var headers = context.Response.Headers;
											headers["Content-Security-Policy"] = string.Concat(ScriptSourcePrefix, nonce, "'; ", ContentSecurityPolicyRemainder);
											headers["X-Content-Type-Options"] = "nosniff";
											headers["X-Frame-Options"] = "SAMEORIGIN";
											headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
											return Task.CompletedTask;
										});
			await _next.Invoke(context);
		}
	}
}
