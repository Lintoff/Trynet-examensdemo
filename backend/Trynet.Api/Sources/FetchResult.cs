using Trynet.Api.Data;

namespace Trynet.Api.Sources;

public sealed record FetchResult(AssignmentSource Source, int Fetched, int Created, int Updated);
