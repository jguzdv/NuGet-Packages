namespace JGUZDV.AspNetCore.TestTools.FakeAuth;

/// <summary>
/// Represents a claim with a type and value.
/// </summary>
/// <param name="Type">The claim type.</param>
/// <param name="Value">The claim value.</param>
public record FakeClaim(string Type, string Value);
