using System.Text.Json.Serialization;

namespace kisatsingen.AIFunctions;

// Why a tool refused, one member per distinction the user needs;
// ToolRefusal.Message carries the details for the model. Stored by name in
// every refusal, so renaming a member changes stored data.
internal enum ToolRefusalReason
{
    SearchIsOff,
    EmptyQuery,
    WebAddressInQuery,
    NationalIdentityNumberInQuery,
    SearchUnavailable,
    SearchLimitReached,
    NoSearchResult,
    FileNotFound,
    InvalidLineRange,
    InvalidOutlineDepth,
    InvalidDocumentSpec,
    InvalidArguments
}

// The default also reads integers, letting a stored 7 through as whichever
// member has that position; refused, it fails the read like any other
// unreadable refusal.
internal sealed class ToolRefusalReasonJsonConverter() : JsonStringEnumConverter<ToolRefusalReason>(namingPolicy: null, allowIntegerValues: false);
