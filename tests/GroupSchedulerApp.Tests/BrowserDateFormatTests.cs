using System.Text.Json;
using GroupSchedulerApp.Services;
using GroupSchedulerApp.Controllers;

namespace GroupSchedulerApp.Tests;

public class BrowserDateFormatTests
{
    // Browsers send datetime-local values without seconds, such as "2026-12-05T13:00".
    // The API reads request bodies with these same default JSON settings.
    [Fact]
    public void MeetingRequests_AcceptDateTimeLocalValuesFromTheBrowser()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new FlexibleDateTimeConverter() } };

        var json = "{\"groupId\":1,\"title\":\"Standup\"," +
                   "\"start\":\"2026-12-05T13:00\",\"end\":\"2026-12-05T14:00\"}";

        var request = JsonSerializer.Deserialize<CreateMeetingRequest>(json, options);

        Assert.NotNull(request);
        Assert.Equal(new DateTime(2026, 12, 5, 13, 0, 0), request!.Start);
        Assert.Equal(new DateTime(2026, 12, 5, 14, 0, 0), request.End);
    }
}