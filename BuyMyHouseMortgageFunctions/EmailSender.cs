using System;
using DAL;
using Domain;
using Microsoft.Azure.Functions.Worker;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BuyMyHouseMortgageFunctions
{
    /// <summary>
    /// Timer-triggered function that runs every morning at 8:00 AM
    /// to send email notifications to customers about their mortgage application status.
    /// Customers can view their mortgage offer for a limited time window.
    /// </summary>
    public class EmailSender
    {
        private readonly ILogger _logger;
        private readonly ApplicationDbContext _context;

        public EmailSender(ILoggerFactory loggerFactory, ApplicationDbContext context)
        {
            _logger = loggerFactory.CreateLogger<EmailSender>();
            _context = context;
        }

        // Runs every morning at 8:00 AM
        [Function("EmailSender")]
        public async Task Run([TimerTrigger("0 0 8 * * *")] MyInfo myTimer)
        {
            _logger.LogInformation("Email sender function started at: {Time}", DateTime.UtcNow);

            // Get all applications that were processed yesterday and have offers
            var yesterday = DateTime.UtcNow.Date.AddDays(-1);
            var today = DateTime.UtcNow.Date;

            var processedApplications = await _context.MortgageApplications
                .Include(m => m.Customer)
                .Include(m => m.House)
                .Include(m => m.MortgageOffer)
                .Where(m => m.ProcessedDate.HasValue
                    && m.ProcessedDate.Value >= yesterday
                    && m.ProcessedDate.Value < today)
                .ToListAsync();

            _logger.LogInformation("Found {Count} applications processed yesterday to notify", processedApplications.Count);

            foreach (var application in processedApplications)
            {
                try
                {
                    await SendStatusNotification(application);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error sending notification for application {ApplicationId}",
                        application.ApplicationId);
                }
            }

            // Also check for expiring offers and notify customers
            await NotifyExpiringOffers();

            _logger.LogInformation("Email sender function completed at: {Time}", DateTime.UtcNow);
        }

        private async Task SendStatusNotification(MortgageApplication application)
        {
            var customer = application.Customer;
            var subject = $"BuyMyHouse - Mortgage Application Update (#{application.ApplicationId})";

            string body;
            if (application.Status == MortgageApplicationStatus.Approved && application.MortgageOffer != null)
            {
                var offer = application.MortgageOffer;
                application.Status = MortgageApplicationStatus.OfferSent;

                body = $@"
Dear {customer.FirstName} {customer.LastName},

Your mortgage application #{application.ApplicationId} for the property at {application.House.Address} has been APPROVED.

Mortgage Offer Details:
- Loan Amount: {offer.OfferedLoanAmount:C}
- Interest Rate: {offer.OfferedInterestRate}%
- Monthly Payment: {offer.OfferedMonthlyPayment:C}
- Loan Term: {offer.OfferedTermYears} years
- Total Repayment: {offer.TotalRepaymentAmount:C}
- Offer Valid Until: {offer.ExpiryDate:dd/MM/yyyy}

Please log in to your account to review and accept this offer before it expires.

Best regards,
BuyMyHouse Mortgage Services";
            }
            else if (application.Status == MortgageApplicationStatus.Rejected)
            {
                body = $@"
Dear {customer.FirstName} {customer.LastName},

We regret to inform you that your mortgage application #{application.ApplicationId} for the property at {application.House.Address} has been declined.

Reason: {application.Notes ?? "Application did not meet the eligibility criteria."}

You are welcome to apply again or contact our team for guidance.

Best regards,
BuyMyHouse Mortgage Services";
            }
            else
            {
                return; // Skip if status is not relevant for notification
            }

            await _context.SaveChangesAsync();

            // In production, this would use SendGrid, Azure Communication Services, or similar
            // For this proof of concept, we log the email content
            _logger.LogInformation(
                "EMAIL NOTIFICATION - To: {Email}, Subject: {Subject}, Body: {Body}",
                customer.Email, subject, body);
        }

        private async Task NotifyExpiringOffers()
        {
            var tomorrow = DateTime.UtcNow.Date.AddDays(1);
            var dayAfterTomorrow = DateTime.UtcNow.Date.AddDays(2);

            var expiringOffers = await _context.MortgageOffers
                .Include(o => o.MortgageApplication)
                    .ThenInclude(m => m.Customer)
                .Where(o => !o.IsAccepted
                    && o.ExpiryDate >= tomorrow
                    && o.ExpiryDate < dayAfterTomorrow)
                .ToListAsync();

            foreach (var offer in expiringOffers)
            {
                var customer = offer.MortgageApplication.Customer;
                _logger.LogInformation(
                    "EXPIRY REMINDER - To: {Email}, Application: {ApplicationId}, Expires: {ExpiryDate}",
                    customer.Email, offer.ApplicationId, offer.ExpiryDate);
            }
        }
    }
}
