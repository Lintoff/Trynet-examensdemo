using Trynet.Api.Data;
using Trynet.Api.Sources;

namespace Trynet.Api.Mail;

public interface IMailAssignmentParser
{

    string Name { get; }

    AssignmentSource Source { get; }

    bool Handles(string senderDomain);

    IReadOnlyList<FetchedAssignment> Parse(ForwardedMail mail, DateTimeOffset receivedAt);
}
