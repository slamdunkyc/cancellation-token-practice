namespace cancellation_token.Services;

public class LargeService
{
    /// <summary>
    /// 順序處理資料 - 模擬長時間運行的任務
    /// </summary>
    /// <param name="cancellationToken">用於監聽取消請求的權杖</param>
    public async Task<string> ProcessDataAsync(CancellationToken cancellationToken)
    {
        try
        {
            Console.WriteLine("開始處理資料...");

            // 模擬複雜的資料處理任務 - 10 個步驟
            for (int i = 1; i <= 10; i++)
            {
                // 【關鍵點1】在每個處理步驟開始前檢查取消請求
                // 如果收到取消請求，會立即拋出 OperationCanceledException
                cancellationToken.ThrowIfCancellationRequested();

                Console.WriteLine($"處理進度: {i}/10");

                // 【關鍵點2】將 CancellationToken 傳遞給所有異步操作
                // Task.Delay 如果被取消，也會拋出 OperationCanceledException
                await Task.Delay(1000, cancellationToken);
            }

            Console.WriteLine("資料處理完成！");
            return "資料處理成功完成！共處理了 10 個步驟。";
        }
        catch (OperationCanceledException)
        {
            // 【關鍵點3】正確處理取消異常
            // 記錄取消事件，然後重新拋出讓上層處理
            Console.WriteLine("資料處理被取消。");
            throw; // 重新拋出讓控制器處理
        }
    }

    /// <summary>
    /// 並行處理多個任務 - 展示並行取消機制
    /// </summary>
    /// <param name="cancellationToken">共享的取消權杖</param>
    public async Task<List<string>> ProcessParallelTasksAsync(CancellationToken cancellationToken)
    {
        try
        {
            Console.WriteLine("開始並行處理任務...");

            // 【關鍵點4】建立多個共享相同 CancellationToken 的任務
            var tasks = new List<Task<string>>();

            for (int i = 1; i <= 5; i++)
            {
                int taskId = i; // 避免閉包陷阱
                // 每個任務都使用相同的 CancellationToken
                tasks.Add(ProcessSingleTaskAsync(taskId, cancellationToken));
            }

            Console.WriteLine($"已建立 {tasks.Count} 個並行任務");

            // 【關鍵點5】Task.WhenAll 的取消行為
            // 如果任何一個任務被取消，整個 WhenAll 操作會被取消
            // 但已經開始的其他任務會繼續執行，除非它們也檢查 CancellationToken
            var results = await Task.WhenAll(tasks);

            Console.WriteLine("所有並行任務完成！");
            return results.ToList();
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine("並行處理被取消。");
            throw; // 重新拋出讓控制器處理
        }
    }

    /// <summary>
    /// 處理單一任務 - 展示任務內的取消檢查機制
    /// </summary>
    /// <param name="taskId">任務編號</param>
    /// <param name="cancellationToken">取消權杖</param>
    private async Task<string> ProcessSingleTaskAsync(
        int taskId,
        CancellationToken cancellationToken
    )
    {
        try
        {
            Console.WriteLine($"任務 {taskId} 開始執行");

            // 模擬不同的處理時間 (2.4秒 到 4.0秒)
            var processingTime = 2000 + (taskId * 400);

            // 【關鍵點6】將長時間操作分段，定期檢查取消請求
            var steps = processingTime / 500; // 每500ms檢查一次

            for (int step = 1; step <= steps; step++)
            {
                // 在每個小步驟前檢查取消狀態
                cancellationToken.ThrowIfCancellationRequested();

                // 使用可取消的延遲
                await Task.Delay(500, cancellationToken);

                if (step % 2 == 0) // 每1秒輸出一次進度
                {
                    Console.WriteLine($"任務 {taskId} 進度: {step * 500}ms/{processingTime}ms");
                }
            }

            var result = $"任務 {taskId} 完成 (處理時間: {processingTime}ms)";
            Console.WriteLine(result);
            return result;
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine($"任務 {taskId} 被取消");
            throw; // 確保取消訊號向上傳播
        }
    }
}
