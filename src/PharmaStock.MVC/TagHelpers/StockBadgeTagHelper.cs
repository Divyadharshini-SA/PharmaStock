using Microsoft.AspNetCore.Razor.TagHelpers;
using PharmaStock.Shared.Enums;

namespace PharmaStock.MVC.TagHelpers;

/// <summary>
/// Custom Tag Helper rendering a Bootstrap status badge for medicine stock levels.
/// Usage: &lt;stock-badge available="12" reorder="20" /&gt;
/// </summary>
[HtmlTargetElement("stock-badge")]
public sealed class StockBadgeTagHelper : TagHelper
{
    public int Available { get; set; }
    public int Reorder { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "span";
        output.TagMode = TagMode.StartTagAndEndTag;

        if (Available <= 0)
        {
            output.Attributes.SetAttribute("class", "badge bg-danger");
            output.Content.SetContent("Out of Stock (0)");
        }
        else if (Available <= Reorder)
        {
            output.Attributes.SetAttribute("class", "badge bg-warning text-dark");
            output.Content.SetContent($"Low Stock ({Available})");
        }
        else
        {
            output.Attributes.SetAttribute("class", "badge bg-success");
            output.Content.SetContent($"In Stock ({Available})");
        }
    }
}

/// <summary>
/// Custom Tag Helper rendering color-coded badges for batch expiry buckets.
/// Usage: &lt;expiry-badge bucket="@item.Bucket" days="@item.DaysUntilExpiry" /&gt;
/// </summary>
[HtmlTargetElement("expiry-badge")]
public sealed class ExpiryBadgeTagHelper : TagHelper
{
    public ExpiryBucket Bucket { get; set; }
    public int Days { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "span";
        output.TagMode = TagMode.StartTagAndEndTag;

        var (css, label) = Bucket switch
        {
            ExpiryBucket.Expired => ("badge bg-danger", $"Expired ({Math.Abs(Days)}d ago)"),
            ExpiryBucket.Within7Days => ("badge bg-danger", $"Critical ({Days}d left)"),
            ExpiryBucket.Within30Days => ("badge bg-warning text-dark", $"Near Expiry ({Days}d)"),
            ExpiryBucket.Within60Days => ("badge bg-info text-dark", $"Watch ({Days}d)"),
            _ => ("badge bg-success", $"Healthy ({Days}d)")
        };

        output.Attributes.SetAttribute("class", css);
        output.Content.SetContent(label);
    }
}
