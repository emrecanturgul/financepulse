using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.Transactions.GetTransaction;

internal sealed class GetTransactionQueryHandler(IAppDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetTransactionQuery, TransactionResponse>
{
    public async Task<TransactionResponse> Handle(GetTransactionQuery request, CancellationToken cancellationToken)
    {
        var item = await (
            from transaction in db.Transactions.AsNoTracking()
            join category in db.Categories.AsNoTracking() on transaction.CategoryId equals category.Id
            // Company in the same filter: another company's id answers exactly like a missing one (404).
            where transaction.Id == request.Id && transaction.CompanyId == currentUser.CompanyId
            select new TransactionResponse(
                transaction.Id, transaction.Date, category.Id, category.Name, category.Type,
                transaction.Amount.Amount, transaction.Amount.Currency, transaction.AmountTry,
                transaction.ExchangeRateUsed, transaction.Description))
            .SingleOrDefaultAsync(cancellationToken);

        return item ?? throw new NotFoundException("İşlem bulunamadı.");
    }
}
