using kisatsingen.Constants;
using Vestfold.Extensions.Metrics.Services;
using MetricTimer = Prometheus.ITimer;

namespace kisatsingen.Services.KnowledgeFiles.Pipeline;

// Every metric the pipeline records, in one place and never throwing: a
// metric must never replace a file's own outcome. A metric that fails is
// logged and skipped.
public sealed class KnowledgeFilePipelineMetrics(IMetricsService metrics, ILogger<KnowledgeFilePipelineMetrics> logger)
{
    private static readonly string Prefix = $"{MetricConstants.MetricsAppPrefix}_knowledge_file";

    public MetricTimer? StartConversion(string contentType, string pool) =>
        StartTimer(
            $"{Prefix}_conversion_duration_seconds",
            "Time spent converting a knowledge file, by content type and pool",
            (MetricConstants.MetricsContentTypeLabelName, contentType),
            (MetricConstants.MetricsPoolLabelName, pool));

    public MetricTimer? StartSlotWait(string pool) =>
        StartTimer(
            $"{Prefix}_conversion_slot_wait_seconds",
            "Time a knowledge file waited for a free conversion slot, by pool",
            (MetricConstants.MetricsPoolLabelName, pool));

    public void Observe(MetricTimer? timer)
    {
        try
        {
            timer?.ObserveDuration();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not record a knowledge-file pipeline timing.");
        }
    }

    // A stop is not recorded: nothing went wrong, and its duration says
    // nothing about converting.
    public void RecordConversionEnded(string contentType, ConversionOutcome outcome, MetricTimer? timer)
    {
        if (outcome == ConversionOutcome.Stopped)
        {
            return;
        }

        Observe(timer);
        CountOutcome(contentType, outcome);
    }

    private void CountOutcome(string contentType, ConversionOutcome outcome)
    {
        try
        {
            metrics.Count(
                $"{Prefix}_converted_total",
                "Knowledge file conversions, by content type and outcome",
                (MetricConstants.MetricsContentTypeLabelName, contentType),
                (MetricConstants.MetricsResultLabelName, ToResultLabel(outcome)));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not count the {Outcome} outcome for a {ContentType} knowledge file.", outcome, contentType);
        }
    }

    private static string ToResultLabel(ConversionOutcome outcome) => outcome switch
    {
        ConversionOutcome.Converted => "converted",
        ConversionOutcome.Rejected => "rejected",
        ConversionOutcome.TimedOut => "timed_out",
        ConversionOutcome.Failed => MetricConstants.MetricsResultFailedLabelValue,
        _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A stopped conversion has no result label, since it is not counted.")
    };

    private MetricTimer? StartTimer(string name, string description, params (string, string)[] labels)
    {
        try
        {
            return metrics.Histogram(name, description, labels);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not start the {Metric} timer.", name);
            return null;
        }
    }
}
