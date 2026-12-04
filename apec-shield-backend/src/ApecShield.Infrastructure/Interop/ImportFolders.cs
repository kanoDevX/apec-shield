using ApecShield.Domain.Bank;
using ApecShield.Domain.Common;
using ApecShield.Infrastructure.Bank;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Interop;

/// <summary>
/// Finds or creates the subcategories named in an import file under the import root. New categories belong to the
/// root's owner (an Editor importing into a shared subtree adds to the owner's tree). Paths deeper than the depth
/// limit are cut at the deepest allowed level.
/// </summary>
internal sealed class ImportFolders(ApecShieldDbContext db, IBankAccessPolicy access, QuestionBankCategory root, bool create)
{
    private readonly Dictionary<string, QuestionBankCategory> _known = new(StringComparer.OrdinalIgnoreCase);

    public int Created { get; private set; }

    public async Task<QuestionBankCategory> ResolveAsync(IReadOnlyList<string> path, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (!create || path.Count == 0)
        {
            return root;
        }

        var current = root;
        var names = path.Take(DomainLimits.MaxCategoryDepth - root.Depth).ToList();
        for (var level = 0; level < names.Count; level++)
        {
            var name = names[level];
            var key = string.Join('/', names.Take(level + 1));
            if (_known.TryGetValue(key, out var known))
            {
                current = known;
                continue;
            }

            var parentId = current.Id;
            var existing = await access.EditableCategories()
                .SingleOrDefaultAsync(c => c.ParentId == parentId && c.Name == name, cancellationToken);
            if (existing is null)
            {
                existing = QuestionBankCategory.Create(root.OwnerTeacherId, name, current);
                db.QuestionBankCategories.Add(existing);
                Created++;
            }

            _known[key] = existing;
            current = existing;
        }

        return current;
    }
}
