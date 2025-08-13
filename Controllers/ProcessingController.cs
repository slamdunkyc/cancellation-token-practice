using cancellation_token.Services;
using Microsoft.AspNetCore.Mvc;

namespace cancellation_token.Controllers;

[ApiController]
[Route("[controller]")]
public class ProcessingController : ControllerBase
{
    private readonly ILogger<ProcessingController> _logger;
    private readonly LargeService _processingService;

    public ProcessingController(
        ILogger<ProcessingController> logger,
        LargeService processingService
    )
    {
        _logger = logger;
        _processingService = processingService;
    }

    /// <summary>
    /// 順序處理 - 逐步執行長時間任務
    /// </summary>
    /// <param name="cancellationToken">
    /// 【重要】ASP.NET Core 會自動將 HTTP 請求的取消事件綁定到這個參數
    /// 當客戶端：
    /// - 中斷連線 (關閉瀏覽器、取消請求)
    /// - 超時 (RequestTimeout)  
    /// - 應用程式關閉
    /// 這個 token 就會收到取消訊號
    /// </param>
    [HttpGet("sequential")]
    public async Task<ActionResult<string>> ProcessSequentialAsync(
        CancellationToken cancellationToken
    )
    {
        try
        {
            _logger.LogInformation("開始順序處理請求");

            // 【關鍵】將 CancellationToken 向下傳遞到服務層
            // 這樣整個調用鏈都能響應取消請求
            var result = await _processingService.ProcessDataAsync(cancellationToken);

            _logger.LogInformation("順序處理完成");
            return Ok(result);
        }
        catch (OperationCanceledException)
        {
            // 【專門處理取消】當以下情況發生時會捕獲這個異常：
            // 1. cancellationToken.ThrowIfCancellationRequested() 
            // 2. Task.Delay(xxx, cancellationToken) 被取消
            // 3. 其他支援 CancellationToken 的異步操作被取消
            _logger.LogInformation("順序處理被使用者取消");
            return BadRequest("順序處理被取消");
        }
        catch (Exception ex)
        {
            // 處理其他非取消的異常
            _logger.LogError(ex, "順序處理過程中發生錯誤");
            return StatusCode(500, "內部伺服器錯誤");
        }
    }

    /// <summary>
    /// 並行處理 - 同時執行多個可取消的任務
    /// </summary>
    /// <param name="cancellationToken">
    /// 這裡沒有 = default，但 ASP.NET Core 會自動提供值
    /// 效果與有 = default 相同
    /// </param>
    [HttpGet("parallel")]
    public async Task<ActionResult<List<string>>> ProcessParallelAsync(
        CancellationToken cancellationToken
    )
    {
        try
        {
            _logger.LogInformation("開始並行處理請求");

            // 【重點】同一個 CancellationToken 會傳遞給所有並行任務
            // 當取消時，所有任務都會收到相同的取消訊號
            var results = await _processingService.ProcessParallelTasksAsync(cancellationToken);

            _logger.LogInformation("並行處理完成，共完成 {Count} 個任務", results.Count);
            return Ok(results);
        }
        catch (OperationCanceledException)
        {
            // 並行處理中，只要有任何一個任務被取消，整個操作就被視為取消
            _logger.LogInformation("並行處理被使用者取消");
            return BadRequest("並行處理被取消");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "並行處理過程中發生錯誤");
            return StatusCode(500, "內部伺服器錯誤");
        }
    }
}
