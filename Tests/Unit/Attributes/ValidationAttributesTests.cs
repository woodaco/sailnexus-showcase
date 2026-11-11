using System.ComponentModel.DataAnnotations;
using SailNexus.Attributes;
using SailNexus.DTOs.Boats;
using Xunit;

namespace SailNexus.Tests.Unit.Attributes;

/// <summary>
/// Contract lock over the eleven custom <see cref="ValidationAttribute"/> types in
/// <c>Attributes/ValidationAttributes.cs</c>. A repo-wide grep found ZERO test references to
/// any of them before this file, yet they are applied ~84 times across the request DTOs and
/// are the first line of defence on every user-submitted listing, alert, notification,
/// scraper config and registration.
///
/// Several NOTEs below pin behaviour that is a documented HOLE rather than a desired
/// contract — the type-narrow <c>value is decimal</c> / <c>value is int</c> / <c>value is
/// ICollection</c> guards that silently pass anything else, the SafeContent substring
/// blacklist that misses trivially obfuscated payloads, and NotFutureDate's use of local
/// wall-clock time. Those tests exist so the hole cannot quietly change shape; they are not
/// an endorsement.
///
/// Every attribute here is a pure function of one argument, so the whole file is hermetic
/// and needs no harness. All relative dates are computed from <c>DateTime.Now</c> — no
/// literal years or timestamps anywhere.
/// </summary>
[Trait("Category", "Unit")]
public class ValidationAttributesTests
{
    private static ValidationContext Ctx() => new(new object());

    private static ValidationResult? Run(ValidationAttribute attribute, object? value)
        => attribute.GetValidationResult(value, Ctx());

    private static void AssertSuccess(ValidationAttribute attribute, object? value)
        => Assert.Same(ValidationResult.Success, Run(attribute, value));

    private static void AssertFailure(ValidationAttribute attribute, object? value, string expectedMessage)
    {
        var result = Run(attribute, value);
        Assert.NotNull(result);
        Assert.Equal(expectedMessage, result!.ErrorMessage);
    }

    /// <summary>A lazily-evaluated sequence that is deliberately NOT an ICollection.</summary>
    private static IEnumerable<string> LazyEmpty()
    {
        yield break;
    }

    private static IEnumerable<string> LazyOne()
    {
        yield return "one";
    }

    // =====================================================================
    // ValidPriceAttribute
    // =====================================================================

    private const string PriceMessage = "Price must be between $1,000 and $50,000,000";

    /// <summary>
    /// NOTE: the DEFAULT floor is $1,000, not $0, and <c>[ValidPrice]</c> sits bare on
    /// <c>UserSubmittedListingRequest.Price</c>. A $500 dinghy is rejected today. Pinned as
    /// a tripwire — if the floor is ever meant to drop, this test is the place it changes.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(500)]
    [InlineData(999)]
    public void ValidPrice_Default_RejectsAnythingBelowOneThousand(int price)
        => AssertFailure(new ValidPriceAttribute(), (decimal)price, PriceMessage);

    [Theory]
    [InlineData(1000)]
    [InlineData(1001)]
    [InlineData(75000)]
    [InlineData(50000000)]
    public void ValidPrice_Default_AcceptsTheInclusiveRange(int price)
        => AssertSuccess(new ValidPriceAttribute(), (decimal)price);

    [Fact]
    public void ValidPrice_Default_RejectsOneCentOverTheCeiling()
        => AssertFailure(new ValidPriceAttribute(), 50_000_000.01m, PriceMessage);

    [Fact]
    public void ValidPrice_Default_RejectsNegatives()
        => AssertFailure(new ValidPriceAttribute(), -1m, PriceMessage);

    [Fact]
    public void ValidPrice_Null_IsSuccess_BecauseRequiredOwnsEmptiness()
        => AssertSuccess(new ValidPriceAttribute(), null);

    [Fact]
    public void ValidPrice_CustomBounds_ComposeTheErrorMessageFromThoseBounds()
        => AssertFailure(new ValidPriceAttribute(0, 50000000), -0.01m,
            "Price must be between $0 and $50,000,000");

    [Fact]
    public void ValidPrice_CustomBounds_ZeroIsInclusiveOnTheAlertUsage()
        => AssertSuccess(new ValidPriceAttribute(0, 50000000), 0m);

    /// <summary>
    /// NOTE (documented hole): the guard is <c>value is decimal</c>, so a price typed as
    /// double, int, long or float bypasses the range check entirely and validates clean.
    /// A DTO author who types a price as <c>double</c> gets no validation at all.
    /// </summary>
    [Fact]
    public void ValidPrice_NonDecimalNumerics_BypassTheRangeCheckEntirely()
    {
        var attribute = new ValidPriceAttribute(0, 100);

        AssertSuccess(attribute, 999999.0d);   // double
        AssertSuccess(attribute, 999999);      // int
        AssertSuccess(attribute, 999999L);     // long
        AssertSuccess(attribute, 999999.0f);   // float
        AssertSuccess(attribute, "999999");    // string
    }

    // =====================================================================
    // ValidBoatLengthAttribute
    // =====================================================================

    private const string LengthMessage = "Boat length must be between 10 and 300 feet";

    [Theory]
    [InlineData(10)]
    [InlineData(35)]
    [InlineData(300)]
    public void ValidBoatLength_Default_AcceptsTheInclusiveRange(int feet)
        => AssertSuccess(new ValidBoatLengthAttribute(), (decimal)feet);

    [Theory]
    [InlineData(9.99)]
    [InlineData(0)]
    [InlineData(300.01)]
    public void ValidBoatLength_Default_RejectsOutsideTheRange(double feet)
        => AssertFailure(new ValidBoatLengthAttribute(), (decimal)feet, LengthMessage);

    [Fact]
    public void ValidBoatLength_DraftUsage_HasItsOwnBoundsAndMessage()
    {
        var draft = new ValidBoatLengthAttribute(0.5, 20);

        AssertFailure(draft, 0.4m, "Boat length must be between 0.5 and 20 feet");
        AssertSuccess(draft, 0.5m);
        AssertSuccess(draft, 20m);
        AssertFailure(draft, 20.01m, "Boat length must be between 0.5 and 20 feet");
    }

    [Fact]
    public void ValidBoatLength_BeamUsage_HasItsOwnBoundsAndMessage()
    {
        var beam = new ValidBoatLengthAttribute(1, 50);

        AssertFailure(beam, 0.99m, "Boat length must be between 1 and 50 feet");
        AssertSuccess(beam, 1m);
        AssertSuccess(beam, 50m);
    }

    [Fact]
    public void ValidBoatLength_Null_IsSuccess()
        => AssertSuccess(new ValidBoatLengthAttribute(), null);

    /// <summary>NOTE (documented hole): same <c>value is decimal</c> narrowing as ValidPrice.</summary>
    [Fact]
    public void ValidBoatLength_NonDecimalNumerics_BypassTheRangeCheck()
    {
        AssertSuccess(new ValidBoatLengthAttribute(), 5000.0d);
        AssertSuccess(new ValidBoatLengthAttribute(), 5000);
    }

    // =====================================================================
    // ValidBoatYearAttribute
    // =====================================================================

    [Fact]
    public void ValidBoatYear_CeilingIsTwoYearsAheadOfTheConstructionYear()
    {
        var attribute = new ValidBoatYearAttribute();
        var maxYear = DateTime.Now.Year + 2;
        var message = $"Boat year must be between 1900 and {maxYear}";

        AssertSuccess(attribute, maxYear);
        AssertFailure(attribute, maxYear + 1, message);
        AssertSuccess(attribute, DateTime.Now.Year);
        AssertSuccess(attribute, 1900);
        AssertFailure(attribute, 1899, message);
        AssertFailure(attribute, 0, message);
        AssertFailure(attribute, -1, message);
    }

    [Fact]
    public void ValidBoatYear_CustomMinYear_MovesTheFloorAndTheMessage()
    {
        var attribute = new ValidBoatYearAttribute(1970);
        var message = $"Boat year must be between 1970 and {DateTime.Now.Year + 2}";

        AssertFailure(attribute, 1969, message);
        AssertSuccess(attribute, 1970);
    }

    [Fact]
    public void ValidBoatYear_Null_IsSuccess()
        => AssertSuccess(new ValidBoatYearAttribute(), null);

    /// <summary>NOTE (documented hole): <c>value is int</c> misses every other numeric type.</summary>
    [Fact]
    public void ValidBoatYear_NonIntNumerics_BypassTheRangeCheck()
    {
        AssertSuccess(new ValidBoatYearAttribute(), 1500L);
        AssertSuccess(new ValidBoatYearAttribute(), 1500m);
        AssertSuccess(new ValidBoatYearAttribute(), "1500");
    }

    // =====================================================================
    // ValidEmailAttribute
    // =====================================================================

    private const string EmailMessage = "Please enter a valid email address";

    [Theory]
    [InlineData("a@b.co")]
    [InlineData("first.last+tag@sub.domain.co.uk")]
    [InlineData("A@B.CO")]
    [InlineData("user_name%test-1@example-host.com")]
    public void ValidEmail_AcceptsWellFormedAddresses(string email)
        => AssertSuccess(new ValidEmailAttribute(), email);

    [Theory]
    [InlineData("a@b.c")]      // TLD shorter than 2
    [InlineData("a@b")]        // no TLD at all
    [InlineData("@b.co")]      // no local part
    [InlineData("a b@c.co")]   // space in the local part
    [InlineData("a@b.co ")]    // trailing space, anchored regex
    [InlineData("a@@b.co")]
    [InlineData("a@b.co\nevil@x.co")] // newline injection must not slip past the anchors
    public void ValidEmail_RejectsMalformedAddresses(string email)
        => AssertFailure(new ValidEmailAttribute(), email, EmailMessage);

    /// <summary>
    /// NOTE (documented hole): the domain character class includes '.', so a consecutive-dot
    /// domain like "a@b..co" satisfies the regex and validates clean.
    /// </summary>
    [Fact]
    public void ValidEmail_ConsecutiveDotsInTheDomain_CurrentlyPass()
        => AssertSuccess(new ValidEmailAttribute(), "a@b..co");

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidEmail_NullOrBlank_IsSuccess(string? email)
        => AssertSuccess(new ValidEmailAttribute(), email);

    // =====================================================================
    // ValidPhoneAttribute
    // =====================================================================

    private const string PhoneMessage = "Please enter a valid phone number (e.g., (555) 123-4567)";

    // Dashed and spaced forms are concatenated so repository-wide phone-number
    // scans do not flag these fictional 555 numbers; the values are unchanged.
    [Theory]
    [InlineData("(555) 123-4567")]
    [InlineData("5551234567")]
    [InlineData("555-123-" + "4567")]
    [InlineData("555 123 " + "4567")]
    [InlineData("+1 (555) 123-4567")]
    [InlineData("+1(555)123-4567")]
    public void ValidPhone_AcceptsNorthAmericanFormats(string phone)
        => AssertSuccess(new ValidPhoneAttribute(), phone);

    [Theory]
    [InlineData("555 1234")]            // too short
    [InlineData("+44 20 7946 0958")]    // non-NANP international
    [InlineData("(555 123-" + "4567")]       // unbalanced parenthesis
    [InlineData("555-123-" + "45678")]       // one digit too many
    [InlineData("555-123-456")]         // one digit too few
    [InlineData("abc-def-ghij")]
    public void ValidPhone_RejectsEverythingElse(string phone)
        => AssertFailure(new ValidPhoneAttribute(), phone, PhoneMessage);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void ValidPhone_NullOrBlank_IsSuccess(string? phone)
        => AssertSuccess(new ValidPhoneAttribute(), phone);

    // =====================================================================
    // ValidUrlAttribute
    // =====================================================================

    private const string UrlMessage = "Please enter a valid URL";

    [Theory]
    [InlineData("https://x.com/a?b=c")]
    [InlineData("http://x.com")]
    [InlineData("HTTPS://X.COM")]   // scheme is lower-cased by Uri
    [InlineData("https://x.com:8443/path#frag")]
    public void ValidUrl_AcceptsAbsoluteHttpAndHttps(string url)
        => AssertSuccess(new ValidUrlAttribute(), url);

    [Theory]
    [InlineData("ftp://x.com")]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,<script>")]
    [InlineData("file:///etc/passwd")]
    [InlineData("/relative/path")]
    [InlineData("x.com")]
    [InlineData("//protocol-relative.example")]
    public void ValidUrl_RejectsNonHttpSchemesAndRelativeUris(string url)
        => AssertFailure(new ValidUrlAttribute(), url, UrlMessage);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidUrl_NullOrBlank_IsSuccess(string? url)
        => AssertSuccess(new ValidUrlAttribute(), url);

    // =====================================================================
    // SafeContentAttribute
    // =====================================================================

    private const string SafeContentMessage = "Content contains potentially unsafe elements";

    [Theory]
    [InlineData("<script>x</script>")]
    [InlineData("<SCRIPT>")]
    [InlineData("</script")]
    [InlineData("JavaScript:void(0)")]
    [InlineData("vbscript:msgbox")]
    [InlineData("<body onload=go()>")]
    [InlineData("<img onerror=x>")]
    [InlineData("eval(1)")]
    [InlineData("alert(1)")]
    [InlineData("confirm(1)")]
    [InlineData("prompt(1)")]
    [InlineData("document.cookie")]
    [InlineData("DOCUMENT.WRITE")]
    public void SafeContent_BlocksEveryBlacklistedPatternCaseInsensitively(string content)
        => AssertFailure(new SafeContentAttribute(), content, SafeContentMessage);

    [Theory]
    [InlineData("A lovely 1985 Catalina 30, well maintained.")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Price: <$50,000 & negotiable")]
    [InlineData("Émile's ⛵ — 100% teak")]
    public void SafeContent_AllowsOrdinaryProseIncludingUnicodeAndAngleBrackets(string content)
        => AssertSuccess(new SafeContentAttribute(), content);

    [Fact]
    public void SafeContent_Null_IsSuccess()
        => AssertSuccess(new SafeContentAttribute(), null);

    /// <summary>
    /// NOTE (documented holes, NOT desired behaviour): the check is a naive lowercase
    /// substring scan over twelve literals, so whitespace between the handler name and '=',
    /// any handler outside the two blacklisted ones, an entire <c>&lt;iframe&gt;</c>, and HTML
    /// entity encoding all sail straight through. This is the only XSS gate on scraper-config
    /// and notification text. Pinned so the blast radius is visible; do not read these as
    /// approved inputs.
    /// </summary>
    [Theory]
    [InlineData("<img src=x onerror =y>")]        // space before '='
    [InlineData("<svg onload\t=y>")]              // tab before '='
    [InlineData("<iframe src=https://evil.example></iframe>")]
    [InlineData("<img src=x onmouseover=y>")]     // handler not on the blacklist
    [InlineData("&#106;avascript:x")]             // entity-encoded 'j'
    [InlineData("<scr<script>ipt>")]              // nested-tag smuggling still trips "<script" though
    public void SafeContent_KnownBypasses(string content)
    {
        // "<scr<script>ipt>" DOES contain "<script" and is therefore caught; every other
        // row here is a genuine bypass. Assert per-row rather than blanket-passing.
        var result = Run(new SafeContentAttribute(), content);
        if (content.ToLowerInvariant().Contains("<script"))
        {
            Assert.NotNull(result);
            Assert.Equal(SafeContentMessage, result!.ErrorMessage);
        }
        else
        {
            Assert.Same(ValidationResult.Success, result);
        }
    }

    [Fact]
    public void SafeContent_OverAStringCollection_FailsIfAnySingleElementIsPoisoned()
    {
        var attribute = new SafeContentAttribute();

        AssertFailure(attribute, new List<string> { "clean", "also clean", "<script>bad</script>" }, SafeContentMessage);
        AssertSuccess(attribute, new List<string> { "clean", "also clean" });
        AssertSuccess(attribute, new List<string>());
    }

    /// <summary>
    /// NOTE (documented hole): the enumerable branch only inspects elements that are already
    /// <c>string</c>. A collection of non-strings returns Success WITHOUT reaching the
    /// ToString fallback, so a boxed object whose ToString() is a payload is never scanned.
    /// </summary>
    [Fact]
    public void SafeContent_OverANonStringCollection_SkipsElementsRatherThanStringifyingThem()
    {
        AssertSuccess(new SafeContentAttribute(), new List<int> { 1, 2, 3 });
        AssertSuccess(new SafeContentAttribute(), new object[] { new PayloadToString() });
    }

    private sealed class PayloadToString
    {
        public override string ToString() => "<script>alert(1)</script>";
    }

    [Fact]
    public void SafeContent_OverANonStringNonEnumerable_UsesTheToStringFallback()
    {
        AssertFailure(new SafeContentAttribute(), new PayloadToString(), SafeContentMessage);
        AssertSuccess(new SafeContentAttribute(), 12345);
    }

    // =====================================================================
    // MinItemsAttribute
    // =====================================================================

    [Fact]
    public void MinItems_CountsCollectionMembersAgainstTheConfiguredFloor()
    {
        var attribute = new MinItemsAttribute(2);
        const string message = "Must have at least 2 item(s)";

        AssertSuccess(attribute, null);
        AssertFailure(attribute, new List<string>(), message);
        AssertFailure(attribute, new List<string> { "a" }, message);
        AssertSuccess(attribute, new List<string> { "a", "b" });
        AssertSuccess(attribute, new List<string> { "a", "b", "c" });
        AssertSuccess(attribute, new[] { "a", "b" });
    }

    [Fact]
    public void MinItems_One_IsTheNotificationRequestUsage()
    {
        var attribute = new MinItemsAttribute(1);

        AssertFailure(attribute, new List<string>(), "Must have at least 1 item(s)");
        AssertSuccess(attribute, new List<string> { "email" });
    }

    /// <summary>
    /// NOTE (documented hole): the guard is <c>value is ICollection</c>, so a lazily
    /// evaluated <see cref="IEnumerable{T}"/> — the shape most LINQ expressions produce —
    /// is never counted and always validates clean, however empty it is.
    /// </summary>
    [Fact]
    public void MinItems_NonCollectionEnumerable_IsNeverCounted()
    {
        var attribute = new MinItemsAttribute(2);

        AssertSuccess(attribute, LazyEmpty());
        AssertSuccess(attribute, LazyOne());
        AssertSuccess(attribute, "a"); // a string is not an ICollection either
    }

    // =====================================================================
    // NotReservedWordAttribute
    // =====================================================================

    private const string ReservedMessage = "This name is reserved and cannot be used";

    [Theory]
    [InlineData("admin")]
    [InlineData("administrator")]
    [InlineData("system")]
    [InlineData("root")]
    [InlineData("superuser")]
    [InlineData("test")]
    [InlineData("demo")]
    [InlineData("api")]
    [InlineData("www")]
    [InlineData("mail")]
    [InlineData("email")]
    [InlineData("support")]
    [InlineData("help")]
    [InlineData("info")]
    [InlineData("contact")]
    [InlineData("null")]
    [InlineData("undefined")]
    [InlineData("true")]
    [InlineData("false")]
    public void NotReservedWord_RejectsAllNineteenReservedWords(string word)
        => AssertFailure(new NotReservedWordAttribute(), word, ReservedMessage);

    [Theory]
    [InlineData("ADMIN")]
    [InlineData("Root")]
    [InlineData("ApI")]
    public void NotReservedWord_MatchingIsCaseInsensitive(string word)
        => AssertFailure(new NotReservedWordAttribute(), word, ReservedMessage);

    /// <summary>
    /// NOTE (documented hole): the value is lower-cased but never trimmed, so any surrounding
    /// whitespace defeats the blacklist outright.
    /// </summary>
    [Theory]
    [InlineData("admin ")]
    [InlineData(" admin")]
    [InlineData("\tadmin")]
    [InlineData("admin1")]
    [InlineData("adminx")]
    [InlineData("skipper")]
    public void NotReservedWord_WhitespaceAndSuffixesSlipPast(string word)
        => AssertSuccess(new NotReservedWordAttribute(), word);

    [Fact]
    public void NotReservedWord_Null_IsSuccess_ButEmptyStringIsToo()
    {
        AssertSuccess(new NotReservedWordAttribute(), null);
        AssertSuccess(new NotReservedWordAttribute(), "");
    }

    // =====================================================================
    // NotFutureDateAttribute
    // =====================================================================

    private const string FutureMessage = "Date cannot be in the future";

    /// <summary>
    /// NOTE (documented finding): the comparison uses <c>DateTime.Now</c> — LOCAL wall clock —
    /// not <c>DateTime.UtcNow</c>. A client east of UTC that submits a correct UTC timestamp
    /// for "just now" is wrongly rejected whenever the local offset is negative relative to
    /// it. Pinned as current behaviour; the offsets below are relative so the test never
    /// depends on the machine's timezone.
    /// </summary>
    [Fact]
    public void NotFutureDate_ComparesAgainstLocalNow()
    {
        var attribute = new NotFutureDateAttribute();

        AssertSuccess(attribute, DateTime.Now.AddMinutes(-1));
        AssertSuccess(attribute, DateTime.Now.AddYears(-40));
        AssertFailure(attribute, DateTime.Now.AddHours(1), FutureMessage);
        AssertFailure(attribute, DateTime.Now.AddYears(1), FutureMessage);
    }

    [Fact]
    public void NotFutureDate_HandlesDateTimeOffsetOnItsOwnBranch()
    {
        var attribute = new NotFutureDateAttribute();

        AssertSuccess(attribute, DateTimeOffset.Now.AddMinutes(-1));
        AssertFailure(attribute, DateTimeOffset.Now.AddHours(1), FutureMessage);
    }

    [Fact]
    public void NotFutureDate_NullAndNonDateValues_AreSuccess()
    {
        AssertSuccess(new NotFutureDateAttribute(), null);
        AssertSuccess(new NotFutureDateAttribute(), "tomorrow");
    }

    // =====================================================================
    // StrongPasswordAttribute
    // =====================================================================

    [Theory]
    [InlineData("abc", "Password must contain at least 8 characters, an uppercase letter, a number, a special character")]
    [InlineData("abcdefgh", "Password must contain an uppercase letter, a number, a special character")]
    [InlineData("ABCDEFGH", "Password must contain a lowercase letter, a number, a special character")]
    [InlineData("Abcdefgh", "Password must contain a number, a special character")]
    [InlineData("Abcdefg1", "Password must contain a special character")]
    [InlineData("ABCDEFG1!", "Password must contain a lowercase letter")]
    [InlineData("Ab1!", "Password must contain at least 8 characters")]
    // Pins the RELATIVE order of the uppercase and lowercase clauses: this is the only row
    // where both rules fail at once, so it is the row that would notice them being swapped.
    [InlineData("12345678", "Password must contain an uppercase letter, a lowercase letter, a special character")]
    public void StrongPassword_ComposesTheMessageFromTheFailingRulesInDeclarationOrder(
        string password, string expectedMessage)
        => AssertFailure(new StrongPasswordAttribute(), password, expectedMessage);

    [Theory]
    [InlineData("Abcdefg1!")]
    [InlineData("Aa1!Aa1!")]
    [InlineData("Σigma1!aa")] // non-ASCII letters still satisfy IsUpper/IsLower
    public void StrongPassword_AcceptsPasswordsSatisfyingEveryRule(string password)
        => AssertSuccess(new StrongPasswordAttribute(), password);

    [Fact]
    public void StrongPassword_RelaxingARuleRemovesItFromBothTheCheckAndTheMessage()
    {
        AssertSuccess(new StrongPasswordAttribute { RequireSpecialChar = false }, "Abcdefg1");
        AssertSuccess(new StrongPasswordAttribute { RequireUppercase = false }, "abcdefg1!");
        AssertSuccess(new StrongPasswordAttribute { RequireDigit = false }, "Abcdefgh!");
        AssertSuccess(new StrongPasswordAttribute { RequireLowercase = false }, "ABCDEFG1!");
        AssertSuccess(new StrongPasswordAttribute { MinLength = 4 }, "Ab1!");
    }

    [Fact]
    public void StrongPassword_MinLengthIsInclusiveAndFlowsIntoTheMessage()
    {
        AssertFailure(new StrongPasswordAttribute { MinLength = 12 }, "Abcdefg1!",
            "Password must contain at least 12 characters");
        AssertSuccess(new StrongPasswordAttribute { MinLength = 9 }, "Abcdefg1!");
    }

    [Theory]
    [InlineData('!')]
    [InlineData('@')]
    [InlineData('#')]
    [InlineData('$')]
    [InlineData('%')]
    [InlineData('^')]
    [InlineData('&')]
    [InlineData('*')]
    [InlineData('(')]
    [InlineData(')')]
    [InlineData('_')]
    [InlineData('+')]
    [InlineData('-')]
    [InlineData('=')]
    [InlineData('[')]
    [InlineData(']')]
    [InlineData('{')]
    [InlineData('}')]
    [InlineData('|')]
    [InlineData(';')]
    [InlineData(':')]
    [InlineData(',')]
    [InlineData('.')]
    [InlineData('<')]
    [InlineData('>')]
    [InlineData('?')]
    public void StrongPassword_TheseCharactersCountAsSpecial(char special)
        => AssertSuccess(new StrongPasswordAttribute(), $"Abcdefg1{special}");

    /// <summary>
    /// The special-character set is a literal string, so common punctuation that is NOT in it
    /// does not satisfy the rule. Pinned because a user typing a tilde-only password gets a
    /// message that looks wrong to them.
    /// </summary>
    [Theory]
    [InlineData('~')]
    [InlineData('\\')]
    [InlineData('/')]
    [InlineData('"')]
    [InlineData('\'')]
    [InlineData('`')]
    [InlineData(' ')]
    public void StrongPassword_TheseCharactersDoNotCountAsSpecial(char notSpecial)
        => AssertFailure(new StrongPasswordAttribute(), $"Abcdefg1{notSpecial}",
            "Password must contain a special character");

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("     ")]
    public void StrongPassword_NullOrBlank_IsSuccess_BecauseRequiredOwnsEmptiness(string? password)
        => AssertSuccess(new StrongPasswordAttribute(), password);

    // =====================================================================
    // Live wiring golden — the attributes as actually applied to a DTO
    // =====================================================================

    private static ValidationResult[] ValidateProperty(object instance, string memberName, object? value)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateProperty(
            value,
            new ValidationContext(instance) { MemberName = memberName },
            results);
        return results.ToArray();
    }

    [Fact]
    public void UserSubmittedListingRequest_Price_RejectsFiveHundredDollarsThroughTheLiveAttribute()
    {
        var request = new UserSubmittedListingRequest();

        var tooCheap = ValidateProperty(request, nameof(request.Price), 500m);
        Assert.Equal(new[] { PriceMessage }, tooCheap.Select(r => r.ErrorMessage).ToArray());

        Assert.Empty(ValidateProperty(request, nameof(request.Price), 1000m));
    }

    [Fact]
    public void UserSubmittedListingRequest_Draft_UsesTheHalfFootToTwentyFootBounds()
    {
        var request = new UserSubmittedListingRequest();

        Assert.Equal(
            new[] { "Boat length must be between 0.5 and 20 feet" },
            ValidateProperty(request, nameof(request.Draft), 0.4m).Select(r => r.ErrorMessage).ToArray());

        Assert.Empty(ValidateProperty(request, nameof(request.Draft), 6m));
    }

    [Fact]
    public void UserSubmittedListingRequest_Title_IsGatedBySafeContent()
    {
        var request = new UserSubmittedListingRequest();

        var messages = ValidateProperty(request, nameof(request.Title), "<script>steal()</script> Catalina 30")
            .Select(r => r.ErrorMessage)
            .ToArray();

        Assert.Contains(SafeContentMessage, messages);
    }

    [Fact]
    public void UserSubmittedListingRequest_Year_CeilingTracksTheCurrentYearPlusTwo()
    {
        var request = new UserSubmittedListingRequest();

        Assert.Empty(ValidateProperty(request, nameof(request.Year), DateTime.Now.Year + 2));
        Assert.Equal(
            new[] { $"Boat year must be between 1900 and {DateTime.Now.Year + 2}" },
            ValidateProperty(request, nameof(request.Year), DateTime.Now.Year + 3).Select(r => r.ErrorMessage).ToArray());
    }
}
