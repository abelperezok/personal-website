using System.Text.Json;
using Amazon.Lambda.APIGatewayEvents;
using Amazon.Lambda.TestUtilities;
using Amazon.SimpleNotificationService;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace ContactForm.Tests;

public class ContactFormFunctionTests
{
    private readonly IAmazonSimpleNotificationService _sns = Substitute.For<IAmazonSimpleNotificationService>();

    private Task<APIGatewayProxyResponse> Post(string? body) =>
        new ContactFormFunction(_sns).PostFunctionHandlerAsync(new APIGatewayProxyRequest { Body = body }, new TestLambdaContext());

    private static string Body(string name = "Sam", string email = "sam@example.com", string message = "Hello", string website = "") =>
        JsonSerializer.Serialize(new { Name = name, Email = email, Message = message, Website = website });

    private int Published() => _sns.ReceivedCalls().Count();

    [Fact]
    public async Task Publishes_a_valid_message()
    {
        var response = await Post(Body());

        Assert.Equal(200, response.StatusCode);
        Assert.Equal(1, Published());
    }

    [Fact]
    public async Task Accepts_lower_case_property_names()
    {
        var response = await Post("""{"name":"Sam","email":"sam@example.com","message":"Hello"}""");

        Assert.Equal(200, response.StatusCode);
        Assert.Equal(1, Published());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("{}")]
    public async Task Rejects_a_bad_body(string? body)
    {
        var response = await Post(body);

        Assert.Equal(400, response.StatusCode);
        Assert.Equal(0, Published());
    }

    [Fact]
    public async Task Rejects_bad_fields()
    {
        var bodies = new[]
        {
            Body(name: " "),
            Body(email: "not-an-address"),
            Body(message: ""),
            Body(name: new string('a', ContactFormFunction.MaxNameLength + 1)),
            Body(message: new string('a', ContactFormFunction.MaxMessageLength + 1))
        };

        foreach (var body in bodies)
        {
            Assert.Equal(400, (await Post(body)).StatusCode);
        }

        Assert.Equal(0, Published());
    }

    [Fact]
    public async Task Silently_drops_a_bot_submission()
    {
        var response = await Post(Body(website: "http://spam.example"));

        Assert.Equal(200, response.StatusCode);
        Assert.Equal(0, Published());
    }

    [Fact]
    public async Task Reports_a_publishing_failure()
    {
        _sns.PublishAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new AmazonSimpleNotificationServiceException("down"));

        var response = await Post(Body());

        Assert.Equal(500, response.StatusCode);
    }
}
