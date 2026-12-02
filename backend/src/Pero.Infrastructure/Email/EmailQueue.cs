using Pero.Application.Common.Interfaces;
using Pero.Domain.Email;

namespace Pero.Infrastructure.Email;

public class EmailQueue : IEmailQueue
{
    private readonly IPeroDbContext _context;
    private readonly IDateTime _clock;

    public EmailQueue(IPeroDbContext context, IDateTime clock)
    {
        _context = context;
        _clock = clock;
    }

    public void Enqueue(string to, string kind, string subject, string htmlBody, string textBody)
    {
        _context.EmailOutbox.Add(new OutboxEmail
        {
            To = to,
            Kind = kind,
            Subject = subject,
            HtmlBody = htmlBody,
            TextBody = textBody,
            CreatedAt = _clock.Now,
        });
    }
}
