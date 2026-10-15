using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace EventPhotoFinder.Services;

// HTML number inputs submit a dot decimal regardless of the server's Windows locale.
public sealed class InvariantDecimalBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext context)
    {
        var value=context.ValueProvider.GetValue(context.ModelName);
        if(value==ValueProviderResult.None)return Task.CompletedTask;
        context.ModelState.SetModelValue(context.ModelName,value);
        var text=value.FirstValue;
        if(string.IsNullOrWhiteSpace(text))context.Result=ModelBindingResult.Success(null);
        else if(decimal.TryParse(text,NumberStyles.AllowDecimalPoint|NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out var amount))context.Result=ModelBindingResult.Success(amount);
        else context.ModelState.TryAddModelError(context.ModelName,"Nhập số hợp lệ, dùng dấu chấm cho phần thập phân.");
        return Task.CompletedTask;
    }
}
