using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using MarkdownDeep;
using NUnit.Framework;

namespace MarkdownDeepTests
{
	/// <summary>
	/// Tests for script injection through markdown syntax and the HnD / DocNet extensions (not through raw html, see XssAttackTests),
	/// using the settings HnD uses to transform messages.
	/// </summary>
	[TestFixture]
	class HnDSafeModeXssTests
	{
		[TestCase("![x](https://example.com/a.png){onerror=alert(1) src=x}", "onerror")]
		[TestCase("![x](https://example.com/a.png){onerror=alert(1) src=x}", "src=\"x\"")]
		[TestCase("[x](https://example.com/){onmouseover=alert(1)}", "onmouseover")]
		[TestCase("[x](https://example.com/){style=position:fixed;top:0}", "style=")]
		[TestCase("[x](https://example.com/){href=javascript:alert(1)}", "javascript:")]
		[TestCase("@quote <script>alert(1)</script>\nquoted\n@end", "<script")]
		[TestCase("@quote <svg/onload=alert(1)>\nquoted\n@end", "<svg")]
		[TestCase("@tabs\n@tab <img src=x onerror=alert(1)>\ncontent\n@end\n@endtabs", "<img src=x")]
		[TestCase("[x](javascript:alert(1))", "<a ")]
		[TestCase("[x](JaVaScRiPt:alert(1))", "<a ")]
		[TestCase("[x](java&#09;script:alert(1))", "<a ")]
		[TestCase("[x](&#106;avascript:alert(1))", "<a ")]
		[TestCase("[x](javascript&colon;alert(1))", "<a ")]
		[TestCase("[x](vbscript:msgbox(1))", "<a ")]
		[TestCase("[x](data:text/html;base64,PHNjcmlwdD5hbGVydCgxKTwvc2NyaXB0Pg==)", "<a ")]
		[TestCase("[x]\n\n[x]: javascript:alert(1)", "<a ")]
		[TestCase("![x](javascript:alert(1))", "<img")]
		public void AttackIsNeutralized(string input, string forbiddenFragment)
		{
			var html = Transform(input);
			StringAssert.DoesNotContain(forbiddenFragment, html);
		}


		[TestCase("[x](https://example.com/a:b?c=1#d)", "<a href=\"https://example.com/a:b?c=1#d\" rel=\"nofollow\">x</a>")]
		[TestCase("[x](http://example.com/)", "<a href=\"http://example.com/\" rel=\"nofollow\">x</a>")]
		[TestCase("[x](/Thread/12#34)", "<a href=\"/Thread/12#34\" rel=\"nofollow\">x</a>")]
		[TestCase("[x](Thread/12)", "<a href=\"Thread/12\" rel=\"nofollow\">x</a>")]
		[TestCase("[x](#top)", "<a href=\"#top\" rel=\"nofollow\">x</a>")]
		[TestCase("[x](url.com){#foo .a .b lang=nl}", "<a href=\"url.com\" id=\"foo\" class=\"a b\" lang=\"nl\" rel=\"nofollow\">x</a>")]
		[TestCase("![x](https://example.com/a.png){width=100 height=50}", "<img src=\"https://example.com/a.png\" alt=\"x\" width=\"100\" height=\"50\" />")]
		[TestCase("@quote Frans\nquoted\n@end", "<p class=\"quote-nickname\">Frans wrote:</p>")]
		[TestCase("@quote <b>x</b>\nquoted\n@end", "<p class=\"quote-nickname\">&lt;b&gt;x&lt;/b&gt; wrote:</p>")]
		[TestCase("@tabs\n@tab C# <code>\ncontent\n@end\n@endtabs", "<label for=\"tab0_1\">C# &lt;code&gt;</label>")]
		public void LegitimateInputIsKept(string input, string expectedFragment)
		{
			var html = Transform(input);
			StringAssert.Contains(expectedFragment, html);
		}


		private static string Transform(string input)
		{
			// same settings as HnDGeneralUtils.TransformMarkdownToHtml
			var md = new Markdown()
					 {
						 HnDMode = true,
						 SafeMode = true,
						 ExtraMode = true,
						 GitHubCodeBlocks = true,
						 MarkdownInHtml = false,
						 AutoHeadingIDs = false,
						 EmojiFilePerName = new Dictionary<string, string>(),
						 EmojiPerSmileyShortcut = new Dictionary<string, string>(),
						 NoFollowLinks = true,
						 HtmlClassTitledImages = "figure",
					 };
			return md.Transform(input.Replace("\n", Environment.NewLine) + Environment.NewLine);
		}
	}
}
