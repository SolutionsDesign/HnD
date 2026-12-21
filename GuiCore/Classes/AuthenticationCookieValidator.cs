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
using System.Collections.Generic;
using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using SD.HnD.BL;
using SD.HnD.DALAdapter.EntityClasses;

namespace SD.HnD.Gui.Classes
{
	/// <summary>
	/// Creates the principal stored in the authentication cookie and validates it regularly against the database, so a changed or reset password,
	/// a ban or a deleted account ends all sessions of that user, not just the one the change was made in.
	/// </summary>
	public static class AuthenticationCookieValidator
	{
		#region Members
		/// <summary>
		/// Claim type of the claim which contains the UserID of the authenticated user.
		/// </summary>
		public static readonly string UserIdClaimType = ClaimTypes.NameIdentifier;
		/// <summary>
		/// Claim type of the claim which contains the security stamp of the user at the time of login.
		/// </summary>
		public static readonly string SecurityStampClaimType = "HnD:SecurityStamp";
		/// <summary>
		/// Key in the authentication properties of the date/time (UTC ticks) the cookie was last validated against the database.
		/// </summary>
		private static readonly string LastValidatedPropertyKey = "HnD:LastValidated";
		/// <summary>
		/// The interval in which a cookie is validated against the database. Within this interval, a cookie is accepted without checking.
		/// </summary>
		private static readonly TimeSpan ValidationInterval = TimeSpan.FromMinutes(5);
		#endregion


		/// <summary>
		/// Creates the principal to store in the authentication cookie for the user specified.
		/// </summary>
		/// <param name="user">The user who has been authenticated.</param>
		/// <returns>principal with the nickname, the userid and the security stamp of the user</returns>
		public static ClaimsPrincipal CreatePrincipal(UserEntity user)
		{
			var claims = new List<Claim>
						 {
							 new Claim(ClaimTypes.Name, user.NickName),
							 new Claim(UserIdClaimType, user.UserID.ToString(CultureInfo.InvariantCulture)),
							 new Claim(SecurityStampClaimType, CreateSecurityStamp(user))
						 };
			return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
		}


		/// <summary>
		/// Gets the UserID stored in the principal specified.
		/// </summary>
		/// <param name="principal">The principal to read the UserID from.</param>
		/// <returns>the UserID, or 0 if the principal isn't authenticated or contains no UserID</returns>
		public static int GetUserID(ClaimsPrincipal principal)
		{
			if(principal?.Identity == null || !principal.Identity.IsAuthenticated)
			{
				return 0;
			}

			var userIdAsString = principal.FindFirst(UserIdClaimType)?.Value;
			return int.TryParse(userIdAsString, NumberStyles.Integer, CultureInfo.InvariantCulture, out var userId) ? userId : 0;
		}


		/// <summary>
		/// Handler for CookieAuthenticationEvents.OnValidatePrincipal. Rejects the cookie if the user no longer exists, is banned, has a different
		/// nickname or if the password changed after the cookie was issued. Cookies of older versions, without UserID and security stamp, are rejected too.
		/// </summary>
		/// <param name="context">The context of the validation.</param>
		public static async Task ValidateAsync(CookieValidatePrincipalContext context)
		{
			if(context.Properties.Items.TryGetValue(LastValidatedPropertyKey, out var lastValidatedAsString) &&
			   long.TryParse(lastValidatedAsString, NumberStyles.Integer, CultureInfo.InvariantCulture, out var lastValidatedTicks) &&
			   (DateTime.UtcNow - new DateTime(lastValidatedTicks, DateTimeKind.Utc)) < ValidationInterval)
			{
				// validated recently, accept.
				return;
			}

			var userId = GetUserID(context.Principal);
			var securityStamp = context.Principal?.FindFirst(SecurityStampClaimType)?.Value;
			var user = (userId > 0 && !string.IsNullOrEmpty(securityStamp)) ? await UserGuiHelper.GetUserAsync(userId) : null;
			if(user == null || user.IsBanned || !string.Equals(user.NickName, context.Principal.Identity.Name, StringComparison.OrdinalIgnoreCase) ||
			   !string.Equals(securityStamp, CreateSecurityStamp(user), StringComparison.Ordinal))
			{
				context.RejectPrincipal();
				await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
				return;
			}

			context.Properties.Items[LastValidatedPropertyKey] = DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture);
			context.ShouldRenew = true;
		}


		/// <summary>
		/// Creates the security stamp for the user specified. It's derived from the stored password hash, so it changes when the password is
		/// changed or reset. The hash itself isn't stored in the cookie.
		/// </summary>
		private static string CreateSecurityStamp(UserEntity user)
		{
			using(var sha256 = SHA256.Create())
			{
				return Convert.ToBase64String(sha256.ComputeHash(Encoding.UTF8.GetBytes(user.Password ?? string.Empty)));
			}
		}
	}
}
