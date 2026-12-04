using ApecShield.Application.Common.Abstractions;
using ApecShield.Domain.Bank;
using ApecShield.Infrastructure.Content;
using ApecShield.Infrastructure.Persistence;

namespace ApecShield.Infrastructure.Bank;

internal sealed class BankAccessPolicy(ApecShieldDbContext db, ICurrentUser currentUser) : IBankAccessPolicy
{
    public Guid TeacherId => currentUser.RequiredUserId();

    public IQueryable<QuestionBankCategory> OwnedCategories()
    {
        var teacherId = TeacherId;
        return db.QuestionBankCategories.Where(c => c.OwnerTeacherId == teacherId);
    }

    public IQueryable<QuestionBankCategory> ReadableCategories()
    {
        var teacherId = TeacherId;
        return db.QuestionBankCategories.Where(c => c.OwnerTeacherId == teacherId
            || db.BankShares.Any(s => s.TeacherId == teacherId && s.OwnerTeacherId == c.OwnerTeacherId
                && c.Path.StartsWith(s.CategoryPath)));
    }

    public IQueryable<QuestionBankCategory> EditableCategories()
    {
        var teacherId = TeacherId;
        return db.QuestionBankCategories.Where(c => c.OwnerTeacherId == teacherId
            || db.BankShares.Any(s => s.TeacherId == teacherId && s.OwnerTeacherId == c.OwnerTeacherId
                && s.Role == BankShareRole.Editor && c.Path.StartsWith(s.CategoryPath)));
    }

    public IQueryable<BankQuestion> ReadableQuestions()
    {
        var categories = ReadableCategories();
        return db.BankQuestions.Where(q => categories.Any(c => c.Id == q.CategoryId));
    }

    public IQueryable<BankQuestion> EditableQuestions()
    {
        var categories = EditableCategories();
        return db.BankQuestions.Where(q => categories.Any(c => c.Id == q.CategoryId));
    }

    public IQueryable<BankQuestionVersion> ReadableVersions()
    {
        var questions = ReadableQuestions();
        return db.BankQuestionVersions.Where(v => questions.Any(q => q.Id == v.BankQuestionId));
    }

    public IQueryable<QuestionBankCategory> Subtree(QuestionBankCategory root, bool includeSubcategories)
    {
        ArgumentNullException.ThrowIfNull(root);
        var path = root.Path;
        var id = root.Id;
        return includeSubcategories
            ? ReadableCategories().Where(c => c.Path.StartsWith(path))
            : ReadableCategories().Where(c => c.Id == id);
    }
}
