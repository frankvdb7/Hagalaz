using Microsoft.AspNetCore.Identity;

namespace Hagalaz.Data.Entities
{
    public class Aspnetuserlogin : IdentityUserLogin<uint>
    {
        public virtual Character User { get; set; } = null!;
    }
}
