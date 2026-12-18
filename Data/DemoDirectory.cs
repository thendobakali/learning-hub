using Lms.Models;
using Microsoft.EntityFrameworkCore;
namespace Lms.Data;

/// <summary>A person and all their roles. Role is the "main" one (used for avatars and grouping).</summary>
public record DemoUser(string Id, string Email, string FullName, string Role, string[] AllRoles)
{
    public bool Has(string role) => AllRoles.Contains(role);
    public string RolesLabel => string.Join(" & ", AllRoles.Select(Ui.RoleLabel));
}

/// <summary>Looks up people by id / role (used by the role switcher and to show names in audit trails).</summary>
public class DemoDirectory(AppDbContext db)
{
    List<DemoUser>? _all;

    public async Task<List<DemoUser>> AllAsync()
    {
        if (_all != null) return _all;
        var rows = await (
            from u in db.Users
            join ur in db.UserRoles on u.Id equals ur.UserId
            join r in db.Roles on ur.RoleId equals r.Id
            select new { u.Id, u.Email, u.FullName, Role = r.Name! }).ToListAsync();
        return _all = rows.GroupBy(x => x.Id).Select(g =>
        {
            var roles = g.Select(x => x.Role).OrderBy(r => r == Roles.Assessor ? 99 : Array.IndexOf(Roles.All, r)).ToArray();
            var f = g.First();
            return new DemoUser(f.Id, f.Email!, f.FullName, roles[0], roles);
        }).OrderBy(u => u.FullName).ToList();
    }

    public async Task<Dictionary<string, DemoUser>> ByIdAsync() => (await AllAsync()).ToDictionary(u => u.Id);

    public async Task<List<DemoUser>> WithRoleAsync(string role) => (await AllAsync()).Where(u => u.Has(role)).ToList();
}
