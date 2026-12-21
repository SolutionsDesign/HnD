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
using Microsoft.AspNetCore.Http;
using SD.HnD.Gui.Classes;

namespace SD.HnD.Gui
{
	/// <summary>
	/// Extension methods for HttpContext
	/// </summary>
	public static class HttpContextExtensions
	{
		/// <summary>
		/// Gets the content security policy nonce for the current request. Every inline script element has to emit this in its nonce attribute,
		/// e.g. &lt;script nonce="@Context.GetCspNonce()"&gt;, otherwise the browser won't run it.
		/// </summary>
		/// <param name="context">The context.</param>
		/// <returns>the nonce for the current request</returns>
		/// <exception cref="InvalidOperationException">when the SecurityHeaders middleware didn't run for this request</exception>
		public static string GetCspNonce(this HttpContext context)
		{
			if(context?.Items[SecurityHeaders.CspNonceItemKey] is string nonce)
			{
				return nonce;
			}
			throw new InvalidOperationException("No CSP nonce available. Is the SecurityHeaders middleware registered before MVC?");
		}
	}
}
