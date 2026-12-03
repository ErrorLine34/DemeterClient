using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace Demeter.Client.Validation
{
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field)]
    public sealed partial class IdentifierAttribute : ValidationAttribute
    {
        [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9_-]{5,29}$")]
        private static partial Regex UsernameShape();

        private static readonly EmailAddressAttribute Email = new();

        public override bool IsValid(object? value)
        {
            // [Required] reports empty input; don't double up on messages.
            if (value is not string s || string.IsNullOrWhiteSpace(s)) return true;

            s = s.Trim();
            return s.Contains('@') ? Email.IsValid(s) : UsernameShape().IsMatch(s);
        }
    }
}
