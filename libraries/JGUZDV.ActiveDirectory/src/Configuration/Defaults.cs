namespace JGUZDV.ActiveDirectory.Configuration;

/// <summary>
/// Defaults for the library.
/// </summary>
public static class Defaults
{
    /// <summary>
    /// A list of known properties in Active Directory.
    /// </summary>
    public static IReadOnlyList<ADPropertyInfo> KnownProperties = new List<ADPropertyInfo>()
    {
        new(PropertyNames.ObjectGuid, typeof(byte[])),
        new(PropertyNames.ObjectSid, typeof(byte[])),
        new(PropertyNames.ThumbnailPhoto, typeof(byte[])),

        new(PropertyNames.WhenChanged, typeof(DateTime)),
        new(PropertyNames.WhenCreated, typeof(DateTime)),

        new(PropertyNames.AccountExpires, typeof(long)),
        new(PropertyNames.BadPasswordTime, typeof(long)),
        new(PropertyNames.LastLogoff, typeof(long)),
        new(PropertyNames.LastLogon, typeof(long)),
        new(PropertyNames.LastLogonTimestamp, typeof(long)),
        new(PropertyNames.LockoutTime, typeof(long)),
        new(PropertyNames.PwdLastSet, typeof(long)),
        new(PropertyNames.BadPwdCount, typeof(int)),
        new(PropertyNames.CountryCode, typeof(int)),
        new(PropertyNames.LogonCount, typeof(int)),
        new(PropertyNames.PrimaryGroupId, typeof(int)),
        new(PropertyNames.SamAccountType, typeof(int)),
        new(PropertyNames.UidNumber, typeof(int)),
        new(PropertyNames.UserAccountControl, typeof(int)),

        new(PropertyNames.CommonName, typeof(string)),
        new(PropertyNames.CountryOrRegion, typeof(string)),
        new(PropertyNames.Company, typeof(string)),
        new(PropertyNames.Department, typeof(string)),
        new(PropertyNames.DisplayName, typeof(string)),
        new(PropertyNames.DistinguishedName, typeof(string)),
        new(PropertyNames.EduPersonAffiliation, typeof(string)),
        new(PropertyNames.EduPersonEntitlement, typeof(string)),
        new(PropertyNames.EduPersonPrincipalName, typeof(string)),
        new(PropertyNames.EduPersonScopedAffiliation, typeof(string)),
        new(PropertyNames.EduPersonTargetedId, typeof(string)),
        new(PropertyNames.EmployeeType, typeof(string)),
        new(PropertyNames.GivenName, typeof(string)),
        new(PropertyNames.HomeDirectory, typeof(string)),
        new(PropertyNames.HomeDrive, typeof(string)),
        new(PropertyNames.Locality, typeof(string)),
        new(PropertyNames.Mail, typeof(string)),
        new(PropertyNames.MailNickname, typeof(string)),
        new(PropertyNames.ManagedObjects, typeof(string)),
        new(PropertyNames.MemberOf, typeof(string)),
        new(PropertyNames.Name, typeof(string)),
        new(PropertyNames.ObjectCategory, typeof(string)),
        new(PropertyNames.ObjectClass, typeof(string)),
        new(PropertyNames.PostalCode, typeof(string)),
        new(PropertyNames.ProtocolSettings, typeof(string)),
        new(PropertyNames.ProxyAddresses, typeof(string)),
        new(PropertyNames.SamAccountName, typeof(string)),
        new(PropertyNames.SerialNumber, typeof(string)),
        new(PropertyNames.Surname, typeof(string)),
        new(PropertyNames.StreetAddress, typeof(string)),
        new(PropertyNames.TelephoneNumber, typeof(string)),
        new(PropertyNames.UserId, typeof(string)),
        new(PropertyNames.UserPrincipalName, typeof(string)),

        new(PropertyNames.TokenGroupsGlobalAndUniversal, typeof(byte[])),
        new(PropertyNames.MsdsTokenGroupNamesGlobalAndUniversal, typeof(string))
    };

    /// <summary>
    /// A list of known claim sources in Active Directory.
    /// </summary>
    public static IReadOnlyList<ClaimSource> KnownClaimSources = new List<ClaimSource>()
        {
            new ("affiliation", "eduPersonAffiliation"),
            new ("department","department"),
            new ("home_directory", "homeDirectory"),
            new ("email", "mail", Casing: Casing.Lower),
            new ("family_name", "sn"),
            new ("given_name", "givenName"),
            new ("name", "displayName"),
            new ("security_identifier", "objectSid", OutputFormats.ByteArrays.SDDL),
            new ("scoped_affiliation", "eduPersonScopedAffiliation"),
            new ("uid", "sAMAccountName"),
            new ("upn", "userPrincipalName"),
        };
}
