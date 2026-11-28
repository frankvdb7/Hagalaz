using Microsoft.AspNetCore.Identity;

namespace Hagalaz.Data.Entities
{
    public class Aspnetuserclaim : IdentityUserClaim<uint>
    {
        public virtual Character User { get; set; } = null!;
    }
}
