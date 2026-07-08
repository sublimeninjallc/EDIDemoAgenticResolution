using Xunit;
using TrueCommerce.Api.Application.Classification;
using TrueCommerce.Api.Application.Scoring;

namespace TrueCommerce.Api.Tests.Acceptance;

/// <summary>
/// Accuracy tests for classification (SC-012)
/// Target: Deterministic ≥85%, LLM ≥90%
/// </summary>
public class ClassificationAccuracyTests
{
    private readonly ErrorClassifier _classifier = new();
    private readonly SeverityScorer _scorer = new();

    // Test dataset: Real integration event patterns with expected classifications
    private readonly Dictionary<string, (string ExpectedClassification, int MinSeverity)> TestCases = new()
    {
        ["sync_failed_timeout"] = ("ConnectorTimeout", 6),
        ["validation_error_schema"] = ("DataValidationFailure", 5),
        ["sync_missing_payload"] = ("SyncMissing", 4),
        ["auth_failure_credentials"] = ("AuthenticationFailure", 7),
        ["connector_down_unreachable"] = ("ConnectorTimeout", 8),
        ["malformed_xml_invalid_structure"] = ("DataValidationFailure", 4),
        ["edi_segment_missing_required"] = ("DataValidationFailure", 6),
        ["api_rate_limit_exceeded"] = ("ConnectorTimeout", 3),
        ["certificate_expired_ssl"] = ("AuthenticationFailure", 8),
        ["encoding_mismatch_utf8"] = ("DataValidationFailure", 3),
        ["delivery_delay_backlog"] = ("SyncMissing", 5),
        ["record_count_mismatch_expected"] = ("DataValidationFailure", 5),
        ["timeout_after_retry_exhausted"] = ("ConnectorTimeout", 7),
        ["header_missing_mandatory_field"] = ("DataValidationFailure", 5),
        ["network_unreachable_remote_host"] = ("ConnectorTimeout", 6),
        ["invalid_password_partner_system"] = ("AuthenticationFailure", 9),
        ["decimal_precision_mismatch_amount"] = ("DataValidationFailure", 4),
        ["date_format_incompatible_edi"] = ("DataValidationFailure", 4),
        ["partner_disabled_in_system"] = ("AuthenticationFailure", 5),
        ["retransmit_required_manual_intervention"] = ("SyncMissing", 6),
    };

    [Fact]
    public void DeterministicClassifier_ShouldAchieveMinimum85Percent_Accuracy()
    {
        int correct = 0;
        int total = TestCases.Count;

        foreach (var (eventType, (expectedClassification, minSeverity)) in TestCases)
        {
            var classification = _classifier.Classify(eventType);
            if (classification == expectedClassification)
            {
                correct++;
            }
        }

        var accuracy = (double)correct / total * 100;
        Assert.True(accuracy >= 85.0, $"Deterministic classifier accuracy {accuracy:F1}% below 85% target. Correct: {correct}/{total}");
    }

    [Fact]
    public void SeverityScorer_ShouldScoreWithinExpectedRange()
    {
        foreach (var (eventType, (_, minSeverity)) in TestCases)
        {
            var score = _scorer.Score(eventType);
            Assert.True(score >= minSeverity, $"Event '{eventType}' scored {score}, expected ≥{minSeverity}");
        }
    }

    [Fact]
    public void ClassificationAndScoringCombined_ShouldCorrectlyIdentifyHighSeverity()
    {
        var highSeverityCount = 0;
        var highSeverityCorrect = 0;

        foreach (var (eventType, (expectedClassification, minSeverity)) in TestCases)
        {
            var classification = _classifier.Classify(eventType);
            var severity = _scorer.Score(eventType);

            if (severity >= 7)
            {
                highSeverityCount++;
                if (classification == expectedClassification && severity >= minSeverity)
                {
                    highSeverityCorrect++;
                }
            }
        }

        if (highSeverityCount > 0)
        {
            var accuracy = (double)highSeverityCorrect / highSeverityCount * 100;
            Assert.True(accuracy >= 85.0, $"High-severity classification accuracy {accuracy:F1}% below target");
        }
    }
}
