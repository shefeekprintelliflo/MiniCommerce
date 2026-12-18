using System.ComponentModel.DataAnnotations;

namespace Microservice.Orders.Options;

// Orders' own identity as a client of Microservice.identity (client credentials grant). Bound from the "ServiceAuth" section.
public class ServiceAuthOptions
{
    public const string SectionName = "ServiceAuth";

    [Required]
    public string ClientId { get; set; } = string.Empty;

    [Required]
    public string ClientSecret { get; set; } = string.Empty;
}
