using ElfinFlip.Domain.Rtsp;

namespace ElfinFlip.UnitTests.Domain;

public sealed class RtspMessageTests
{
    [Fact]
    public void Serializes_a_request_with_body_and_content_length()
    {
        var request = RtspMessage.Request("GET_PARAMETER", "rtsp://localhost/wfd1.0", 2, body: "wfd_video_formats\r\n");

        Assert.Equal(
            "GET_PARAMETER rtsp://localhost/wfd1.0 RTSP/1.0\r\nCSeq: 2\r\nContent-Type: text/parameters\r\nContent-Length: 19\r\n\r\nwfd_video_formats\r\n",
            request.Serialize());
    }

    [Fact]
    public void Serializes_a_response_without_body()
    {
        var response = RtspMessage.Response(200, "OK", 3, [new("Public", "org.wfa.wfd1.0")]);

        Assert.Equal("RTSP/1.0 200 OK\r\nCSeq: 3\r\nPublic: org.wfa.wfd1.0\r\n\r\n", response.Serialize());
        Assert.Equal(200, response.StatusCode);
        Assert.Null(response.Method);
    }
}
