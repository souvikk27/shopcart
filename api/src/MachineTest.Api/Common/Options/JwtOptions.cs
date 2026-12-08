using System.ComponentModel.DataAnnotations;

namespace MachineTest.Api.Common.Options;

public sealed class JwtOptions
{
    [Required, MinLength(32)]
    public string Key { get; set; } = string.Empty;

    [Required]
    public string Issuer { get; set; } = string.Empty;

    [Required]
    public string Audience { get; set; } = string.Empty;

    [Range(0, 300)]
    public int ClockSkewSeconds { get; set; } = 30;

    [Range(1, 1440)]
    public int AccessTokenMinutes { get; set; } = 15;
}
