using Microsoft.AspNetCore.Identity;

namespace Pero.Domain.Identity;

public class AppRole : IdentityRole<Guid>
{
    public AppRole()
    {
    }

    public AppRole(string name) : base(name)
    {
    }

    public string? Description { get; set; }
}