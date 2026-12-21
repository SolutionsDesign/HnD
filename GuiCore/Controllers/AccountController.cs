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
using System.Linq;
using System.Net;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Caching.Memory;
using SD.HnD.BL;
using SD.HnD.Gui.Classes;
using SD.HnD.Gui.Models;
using SD.HnD.Utility;


namespace SD.HnD.Gui.Controllers
{
	/// <summary>
	/// Controller for Account related actions. 
	/// </summary>
	/// <remarks>The async methods don't use an Async suffix. This is by design, due to: https://github.com/dotnet/aspnetcore/issues/8998</remarks>
	public class AccountController : Controller
	{
		private IMemoryCache _cache;


		public AccountController(IMemoryCache cache)
		{
			_cache = cache;
		}


		[Authorize]
		[HttpGet]
		public async Task<ActionResult> Bookmarks()
		{
			var bookmarkData = await UserGuiHelper.GetBookmarksAggregatedDataAsync(this.HttpContext.Session.GetUserID());
			var viewData = new ThreadsData() {ThreadRows = bookmarkData};
			return View(viewData);
		}


		[Authorize]
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<ActionResult> UpdateBookmarks(int[] threadIdsToUnbookmark)
		{
			// the user manager will take care of threads which are passed to this method and which don't exist. We'll only do a limit
			if(threadIdsToUnbookmark != null && threadIdsToUnbookmark.Length < 100 && threadIdsToUnbookmark.Length > 0)
			{
				await UserManager.RemoveBookmarksAsync(threadIdsToUnbookmark, this.HttpContext.Session.GetUserID());
			}

			return RedirectToAction("Bookmarks");
		}


		[HttpGet]
		[Authorize]
		public async Task<ActionResult> Threads(int pageNo = 1)
		{
			var userID = this.HttpContext.Session.GetUserID();
			if(userID <= 0)
			{
				// not found
				return RedirectToAction("Index", "Home");
			}

			int rowCount = this.HttpContext.Session.GetInt32(SessionKeys.MyThreadsRowCount) ?? 0;
			if(rowCount <= 0)
			{
				rowCount = await UserGuiHelper.GetRowCountLastThreadsForUserAsync(this.HttpContext.Session.GetForumsWithActionRight(ActionRights.AccessForum), userID,
																				  this.HttpContext.Session.GetForumsWithActionRight(ActionRights.ViewNormalThreadsStartedByOthers),
																				  userID);
				this.HttpContext.Session.SetInt32(SessionKeys.MyThreadsRowCount, rowCount);
			}

			var systemSettings = await _cache.GetSystemDataAsync();
			int pageSize = systemSettings.PageSizeSearchResults;
			if(pageSize <= 0)
			{
				pageSize = 50;
			}

			int rowCountCapped = rowCount;
			if(rowCount > 500)
			{
				// maximum is 500
				rowCountCapped = 500;
			}

			int numberOfPages = (rowCountCapped / pageSize);
			if((numberOfPages * pageSize) < rowCountCapped)
			{
				numberOfPages++;
			}

			var data = new MyThreadsData() {RowCount = rowCount, NumberOfPages = numberOfPages, PageNo = pageNo};
			data.ThreadRows = await UserGuiHelper.GetLastThreadsForUserAggregatedDataAsync(this.HttpContext.Session.GetForumsWithActionRight(ActionRights.AccessForum), userID,
																						   this.HttpContext.Session.GetForumsWithActionRight(ActionRights.ViewNormalThreadsStartedByOthers),
																						   userID, pageSize, pageNo);
			return View(data);
		}


		[HttpGet]
		[Authorize]
		public async Task<ActionResult> EditProfile()
		{
			var user = await UserGuiHelper.GetUserAsync(this.HttpContext.Session.GetUserID());
			if(user == null)
			{
				// not found
				return RedirectToAction("Index", "Home");
			}

			var data = new EditProfileData()
					   {
						   AutoSubscribeToThread = user.AutoSubscribeToThread,
						   EmailAddress = user.EmailAddress,
						   EmailAddressIsPublic = user.EmailAddressIsPublic ?? false,
						   NickName = user.NickName,
						   DateOfBirth = user.DateOfBirth,
						   Occupation = user.Occupation ?? string.Empty,
						   Location = user.Location ?? string.Empty,
						   Signature = user.Signature ?? string.Empty,
						   Website = user.Website ?? string.Empty,
						   IconURL = user.IconURL ?? string.Empty,
						   DefaultNumberOfMessagesPerPage = user.DefaultNumberOfMessagesPerPage
					   };
			data.Sanitize();
			return View(data);
		}


		[HttpPost]
		[Authorize]
		[ValidateAntiForgeryToken]
		public async Task<ActionResult> EditProfile(EditProfileData data)
		{
			var userID = this.HttpContext.Session.GetUserID();
			if(userID <= 0)
			{
				// not found
				return RedirectToAction("Index", "Home");
			}

			if(!ModelState.IsValid)
			{
				return View(data);
			}

			data.Sanitize();
			var user = await UserGuiHelper.GetUserAsync(userID);
			if(user == null)
			{
				// not found
				return RedirectToAction("Index", "Home");
			}

			// Changing the password or the email address requires the current password, so someone who gets hold of a logged in session can't
			// take over the account permanently. The email address is stored html encoded, so decode it before comparing.
			var passwordChanged = !string.IsNullOrWhiteSpace(data.NewPassword);
			var emailAddressChanged = string.Compare(WebUtility.HtmlDecode(user.EmailAddress), data.EmailAddress, StringComparison.OrdinalIgnoreCase) != 0;
			if((passwordChanged || emailAddressChanged) && !HnDGeneralUtils.ComparePbkdf2HashedPassword(user.Password, data.CurrentPassword))
			{
				ModelState.AddModelError(nameof(EditProfileData.CurrentPassword), "Please specify your current password to change your password or email address.");
				return View(data);
			}

			data.StripProtocolsFromUrls();
			var result = await UserManager.UpdateUserProfileAsync(userID, data.DateOfBirth, data.EmailAddress, data.EmailAddressIsPublic, data.IconURL, data.Location,
																  data.Occupation, data.NewPassword, data.Signature, data.Website, this.HttpContext.Session.GetUserTitleID(),
																  data.AutoSubscribeToThread, data.DefaultNumberOfMessagesPerPage, null, null);
			if(result)
			{
				this.HttpContext.Session.UpdateUserSettings(data);
				if(passwordChanged)
				{
					// The password is part of the security stamp in the authentication cookie, so the current cookie is no longer valid. Issue a new
					// one, so this session stays logged in. Other sessions of this user are logged out.
					var updatedUser = await UserGuiHelper.GetUserAsync(userID);
					var currentAuthentication = await this.HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
					await this.HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, AuthenticationCookieValidator.CreatePrincipal(updatedUser),
													   currentAuthentication?.Properties);
				}

				return RedirectToAction("ViewProfile", "User", new {userId = userID});
			}

			return View(data);
		}


		[HttpPost]
		[Authorize]
		[ValidateAntiForgeryToken]
		public async Task<ActionResult> ToggleBanFlagForUser(int id = 0)
		{
			if(id < 2 || id == this.HttpContext.Session.GetUserID())
			{
				// not allowed
				return RedirectToAction("Index", "Home");
			}

			if(!this.HttpContext.Session.HasSystemActionRights() || !this.HttpContext.Session.HasSystemActionRight(ActionRights.UserManagement))
			{
				return RedirectToAction("Index", "Home");
			}

			var result = await UserManager.ToggleBanFlagValueAsync(id);
			return RedirectToAction("ViewProfile", "User", new {userId = id});
		}


		[AllowAnonymous]
		[HttpGet]
		public ActionResult Register()
		{
			return View(new NewProfileData() {DefaultNumberOfMessagesPerPage = (short)this.HttpContext.Session.GetUserDefaultNumberOfMessagesPerPage()});
		}


		[HttpPost]
		[ValidateAntiForgeryToken]
		[EnableRateLimiting(RateLimiterPolicyNames.AccountForms)]
		public async Task<ActionResult> Register(NewProfileData data)
		{
			if(!ModelState.IsValid)
			{
				return View(data);
			}

			data.Sanitize();
			data.StripProtocolsFromUrls();

			var nickNameExists = await UserGuiHelper.CheckIfNickNameExistAsync(data.NickName);
			if(nickNameExists)
			{
				ModelState.AddModelError("NickName", "NickName already exists");
				return View(data);
			}

			var result = await UserManager.RegisterNewUserAsync(data.NickName, data.DateOfBirth, data.EmailAddress, data.EmailAddressIsPublic, data.IconURL,
																HnDGeneralUtils.GetRemoteIPAddressAsIP4String(this.HttpContext.Connection.RemoteIpAddress), data.Location,
																data.Occupation, data.Signature, data.Website,
																ApplicationAdapter.GetEmailData(this.Request.Host.Host, EmailTemplate.RegistrationReply),
																data.AutoSubscribeToThread, data.DefaultNumberOfMessagesPerPage);
			if(result > 0)
			{
				this.HttpContext.Session.UpdateUserSettings(data);
				return RedirectToAction("Login", "Account");
			}

			return View(data);
		}


		[AllowAnonymous]
		[HttpGet]
		public ActionResult ResetPassword()
		{
			return View(new ResetPasswordData());
		}


		[HttpPost]
		[ValidateAntiForgeryToken]
		[EnableRateLimiting(RateLimiterPolicyNames.AccountForms)]
		public async Task<IActionResult> ResetPassword(ResetPasswordData data)
		{
			if(!ModelState.IsValid)
			{
				return View(data);
			}

			// Only send the reset link if the user exists and the email address specified is the one registered with the user. The response is the 
			// same in all cases, so this form can't be used to find out which nicknames and email addresses are registered. The email address
			// is stored html encoded, so decode it before comparing.
			var user = await UserGuiHelper.GetUserAsync(data.NickName);
			if(user != null && string.Compare(WebUtility.HtmlDecode(user.EmailAddress), data.EmailAddress, StringComparison.OrdinalIgnoreCase) == 0)
			{
				await PerformResetPasswordAsync(data);
			}

			data.EmailSent = true;
			return View(data);
		}


		[AllowAnonymous]
		[HttpGet]
		public async Task<ActionResult> SpecifyNewPassword(string tokenId)
		{
			// the token might be invalid or non existent.
			var resetToken = await UserGuiHelper.GetPasswordResetTokenAsync(tokenId);
			if(resetToken == null)
			{
				return RedirectToAction("Index", "Home");
			}

			return View();
		}


		[AllowAnonymous]
		[HttpPost]
		[EnableRateLimiting(RateLimiterPolicyNames.AccountForms)]
		public async Task<ActionResult> SpecifyNewPassword(NewPasswordData data, string tokenId)
		{
			// the token might be invalid or non existent.
			var passwordResetToken = await UserGuiHelper.GetPasswordResetTokenAsync(tokenId);
			if(passwordResetToken == null)
			{
				return RedirectToAction("Index", "Home");
			}

			if(!ModelState.IsValid)
			{
				return View(data);
			}

			if(string.IsNullOrWhiteSpace(data.NewPassword))
			{
				data.NewPassword = string.Empty;
				data.ConfirmNewPassword = string.Empty;
				return View(data);
			}

			var result = await UserManager.ResetPasswordAsync(data.NewPassword, passwordResetToken);
			if(!result)
			{
				return View(data);
			}

			// all done, user can now login.
			return RedirectToAction("Login", "Account");
		}


		[AllowAnonymous]
		[HttpGet]
		public ActionResult Login(string returnUrl)
		{
			ViewBag.ReturnUrl = returnUrl;
			return View();
		}


		[HttpPost]
		[Authorize]
		public async Task<IActionResult> Logout()
		{
			await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
			this.HttpContext.Session.Clear();
			return RedirectToLocal("~/");
		}


		[HttpPost]
		[ValidateAntiForgeryToken]
		[EnableRateLimiting(RateLimiterPolicyNames.AccountForms)]
		public async Task<IActionResult> Login(LoginData data, string returnUrl)
		{
			if(!ModelState.IsValid)
			{
				return View(data);
			}

			var result = await PerformLoginAsync(data);
			switch(result)
			{
				case SecurityManager.AuthenticateResult.AllOk:
					return RedirectToLocal(returnUrl);
				default:
					return View(data);
			}
		}


		private async Task<SecurityManager.AuthenticateResult> PerformLoginAsync(LoginData data)
		{
			if(_cache.IsLoginBlockedForNickName(data.NickName))
			{
				ModelState.AddModelError(string.Empty, "Too many failed login attempts for this User name. Please try again in a few minutes.");
				return SecurityManager.AuthenticateResult.WrongUsernamePassword;
			}

			var (authenticateResult, user) = await SecurityManager.AuthenticateUserAsync(data.NickName, data.Password);

			switch(authenticateResult)
			{
				case SecurityManager.AuthenticateResult.AllOk:
					_cache.ClearFailedLoginAttempts(data.NickName);

					// authenticated
					// Save session cacheable data. Start with a clean session, so nothing from before the login (or planted by someone else) is kept.
					this.HttpContext.Session.Clear();
					await this.HttpContext.Session.LoadUserSessionDataAsync(user);
					this.HttpContext.Session.SetInt32(SessionKeys.SessionInitialized, 1);

					// update last visit date in db
					await UserManager.UpdateLastVisitDateForUserAsync(user.UserID);

					// done
					var authProperties = new AuthenticationProperties() {IsPersistent = data.RememberMe};
					await this.HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, AuthenticationCookieValidator.CreatePrincipal(user),
													   authProperties);

					// Audit the login action, if it was defined to be logged for this role.
					if(this.HttpContext.Session.CheckIfNeedsAuditing(AuditActions.AuditLogin))
					{
						await SecurityManager.AuditLoginAsync(this.HttpContext.Session.GetUserID());
					}

					break;
				case SecurityManager.AuthenticateResult.IsBanned:
					ModelState.AddModelError(string.Empty, "You are banned. Login won't work for you.");
					break;
				case SecurityManager.AuthenticateResult.WrongUsernamePassword:
					if(user != null && user.UserID > 0)
					{
						// existing user, count the failed attempt
						_cache.RegisterFailedLoginAttempt(data.NickName);
					}

					ModelState.AddModelError(string.Empty, "You specified a wrong User name - Password combination. Please try again.");
					break;
			}

			return authenticateResult;
		}


		private async Task PerformResetPasswordAsync(ResetPasswordData data)
		{
			await UserManager.EmailPasswordResetLink(data.NickName, ApplicationAdapter.GetEmailData(this.Request.Host.Host, EmailTemplate.ResetPasswordLink))
							 .ConfigureAwait(false);
		}


		private ActionResult RedirectToLocal(string returnUrl)
		{
			if(Url.IsLocalUrl(returnUrl))
			{
				return Redirect(returnUrl);
			}

			return RedirectToAction("Index", "Home");
		}
	}
}