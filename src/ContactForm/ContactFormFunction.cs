using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Mail;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Amazon.Lambda.APIGatewayEvents;
using Amazon.Lambda.Core;
using Amazon.SimpleNotificationService;

// Assembly attribute to enable the Lambda function's JSON input to be converted into a .NET class.
[assembly: LambdaSerializer(typeof(Amazon.Lambda.Serialization.SystemTextJson.DefaultLambdaJsonSerializer))]

namespace ContactForm
{
    public class ContactFormFunction
    {
        public const int MaxNameLength = 100;
        public const int MaxEmailLength = 254;
        public const int MaxMessageLength = 4000;

        private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

        private readonly IAmazonSimpleNotificationService _snsClient;

        public ContactFormFunction(IAmazonSimpleNotificationService snsClient)
        {
            _snsClient = snsClient;
        }

        public ContactFormFunction() : this(new AmazonSimpleNotificationServiceClient())
        {
        }

        public async Task<APIGatewayProxyResponse> PostFunctionHandlerAsync(APIGatewayProxyRequest apigProxyEvent, ILambdaContext context)
        {
            var input = Parse(apigProxyEvent.Body);
            if (input is null)
            {
                return Response(HttpStatusCode.BadRequest, false);
            }

            // Hidden field that people never see. If it is filled in, a bot sent the form.
            if (!string.IsNullOrEmpty(input.Website))
            {
                return Response(HttpStatusCode.OK, true);
            }

            var name = SingleLine(input.Name);
            var email = SingleLine(input.Email);
            var message = input.Message?.Trim() ?? "";

            if (!IsWithin(name, MaxNameLength) || !IsWithin(email, MaxEmailLength) ||
                !IsWithin(message, MaxMessageLength) || !MailAddress.TryCreate(email, out _))
            {
                return Response(HttpStatusCode.BadRequest, false);
            }

            try
            {
                var topicArn = Environment.GetEnvironmentVariable("CONTACT_SNS_TOPIC");
                await _snsClient.PublishAsync(topicArn, FormatMessage(name, email, message), "Contact form message");
            }
            catch (Exception ex)
            {
                context.Logger.LogError($"Publishing the contact message failed: {ex}");
                return Response(HttpStatusCode.InternalServerError, false);
            }

            return Response(HttpStatusCode.OK, true);
        }

        private static ContactFormMessage? Parse(string? body)
        {
            if (string.IsNullOrWhiteSpace(body))
            {
                return null;
            }

            try
            {
                return JsonSerializer.Deserialize<ContactFormMessage>(body, JsonOptions);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static string SingleLine(string? value) =>
            (value ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim();

        private static bool IsWithin(string value, int maxLength) =>
            value.Length > 0 && value.Length <= maxLength;

        private static string FormatMessage(string name, string email, string message)
        {
            var result = new StringBuilder();
            result.AppendLine($"Message from: {name} <{email}>");
            result.AppendLine("--------------------------------------");
            result.AppendLine(message);
            result.AppendLine("--------------------------------------");
            return result.ToString();
        }

        private static APIGatewayProxyResponse Response(HttpStatusCode status, bool success) => new()
        {
            Body = JsonSerializer.Serialize(new { success }),
            StatusCode = (int)status,
            Headers = new Dictionary<string, string>
            {
                { "Content-Type", "application/json" },
                { "Access-Control-Allow-Origin", Environment.GetEnvironmentVariable("ALLOWED_ORIGIN") ?? "" }
            }
        };
    }
}
