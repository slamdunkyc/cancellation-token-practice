# CancellationToken 實作指南

這是一個完整的 ASP.NET Core CancellationToken 實作教學，包含實作重點、最佳實踐和常見問題解答。

## 🎯 **什麼是 CancellationToken？**

`CancellationToken` 是 .NET 中用於優雅取消異步操作的機制。在 ASP.NET Core 中，它會自動綁定到 HTTP 請求的生命週期。

### 取消的觸發條件
- ✅ 客戶端中斷連線 (關閉瀏覽器、取消請求)
- ✅ 請求超時 (RequestTimeout)
- ✅ 應用程式關閉
- ✅ 手動呼叫 `Cancel()`

## 🔑 **實作的 6 大關鍵點**

### 1. 在 Controller 中宣告 CancellationToken 參數

```csharp
[HttpGet("process")]
public async Task<ActionResult<string>> ProcessAsync(CancellationToken cancellationToken)
{
    // ASP.NET Core 會自動注入取消權杖
}
```

**關於 `= default` 的問題：**

```csharp
// 方式一：有預設值
public async Task ProcessAsync(CancellationToken cancellationToken = default)

// 方式二：無預設值  
public async Task ProcessAsync(CancellationToken cancellationToken)
```

**差異說明：**
- **有 `= default`**: 如果調用時沒有傳遞參數，使用 `CancellationToken.None` (永不取消)
- **無 `= default`**: 調用時必須傳遞參數，否則編譯錯誤

**在 ASP.NET Core Web API 中：**
- 兩種寫法效果相同，因為 ASP.NET Core 會自動提供 CancellationToken
- 建議使用 `= default`，讓方法更容易單元測試

### 2. 定期檢查取消請求

```csharp
for (int i = 0; i < 10; i++)
{
    // 【重要】在每個處理步驟前檢查取消狀態
    cancellationToken.ThrowIfCancellationRequested();
    
    // 執行實際工作...
    await SomeWorkAsync();
}
```

**為什麼要定期檢查？**
- CancellationToken 不會自動中斷正在執行的程式碼
- 必須主動檢查並拋出 `OperationCanceledException`

### 3. 將 CancellationToken 傳遞給所有異步操作

```csharp
// ✅ 正確：傳遞 CancellationToken
await Task.Delay(1000, cancellationToken);
await httpClient.GetAsync(url, cancellationToken);
await dbContext.SaveChangesAsync(cancellationToken);

// ❌ 錯誤：沒有傳遞，無法取消
await Task.Delay(1000);
await httpClient.GetAsync(url);
await dbContext.SaveChangesAsync();
```

### 4. 正確處理 OperationCanceledException

```csharp
try
{
    await LongRunningOperationAsync(cancellationToken);
}
catch (OperationCanceledException)
{
    // 記錄取消事件
    _logger.LogInformation("操作被取消");
    
    // 重新拋出或回傳適當的 HTTP 回應
    return BadRequest("操作被取消");
    
    // 注意：不要 catch (Exception ex) 處理 OperationCanceledException
}
```

### 5. 並行任務的取消處理

```csharp
var tasks = new List<Task<string>>();

// 所有任務共享同一個 CancellationToken
for (int i = 0; i < 5; i++)
{
    tasks.Add(ProcessTaskAsync(i, cancellationToken));
}

// Task.WhenAll：任一任務取消，整個操作取消
var results = await Task.WhenAll(tasks);
```

### 6. 分段檢查長時間操作

```csharp
// 將 5 秒的操作分成 10 個 500ms 的小段
for (int i = 0; i < 10; i++)
{
    cancellationToken.ThrowIfCancellationRequested();
    await Task.Delay(500, cancellationToken);
}

// 而不是一次延遲 5 秒
// await Task.Delay(5000, cancellationToken); // 取消回應較慢
```

## 📝 **實作檢查清單**

### Controller 層
- [ ] 在 action 方法中宣告 `CancellationToken` 參數
- [ ] 將 token 傳遞給服務層
- [ ] 使用 `catch (OperationCanceledException)` 處理取消
- [ ] 回傳適當的 HTTP 狀態碼 (通常是 400 Bad Request)

### Service 層  
- [ ] 接受 `CancellationToken` 參數
- [ ] 在迴圈中定期檢查 `cancellationToken.ThrowIfCancellationRequested()`
- [ ] 將 token 傳遞給所有異步操作
- [ ] 重新拋出 `OperationCanceledException`

### 並行處理
- [ ] 所有任務使用相同的 `CancellationToken`
- [ ] 在 `Task.WhenAll` 外層捕獲 `OperationCanceledException`
- [ ] 確保每個任務內部也檢查取消狀態

## 🚫 **常見錯誤**

### ❌ 錯誤 1：忘記傳遞 CancellationToken
```csharp
// 錯誤
await Task.Delay(1000);

// 正確  
await Task.Delay(1000, cancellationToken);
```

### ❌ 錯誤 2：不檢查取消狀態
```csharp
// 錯誤：長時間運行且不檢查取消
for (int i = 0; i < 1000000; i++)
{
    // 大量計算，無法取消
    ComplexCalculation();
}

// 正確：定期檢查
for (int i = 0; i < 1000000; i++)
{
    if (i % 1000 == 0) // 每 1000 次檢查一次
        cancellationToken.ThrowIfCancellationRequested();
    
    ComplexCalculation();
}
```

### ❌ 錯誤 3：吞掉取消異常
```csharp
// 錯誤：取消異常被通用異常處理吞掉
try
{
    await ProcessAsync(cancellationToken);
}
catch (Exception ex) // 這會捕獲 OperationCanceledException
{
    return StatusCode(500, "錯誤");
}

// 正確：先捕獲取消異常
try
{
    await ProcessAsync(cancellationToken);
}
catch (OperationCanceledException)
{
    return BadRequest("操作被取消");
}
catch (Exception ex)
{
    return StatusCode(500, "其他錯誤");
}
```

### ❌ 錯誤 4：不重新拋出取消異常
```csharp
// 錯誤：Service 層吞掉異常
catch (OperationCanceledException)
{
    return "操作被取消"; // 不應該回傳正常結果
}

// 正確：重新拋出讓上層處理
catch (OperationCanceledException)
{
    _logger.LogInformation("操作被取消");
    throw; // 重新拋出
}
```

## 🧪 **測試建議**

### 單元測試
```csharp
[Test]
public async Task Should_Cancel_When_Token_Cancelled()
{
    // Arrange
    using var cts = new CancellationTokenSource();
    var service = new MyService();
    
    // Act & Assert
    var task = service.ProcessAsync(cts.Token);
    cts.Cancel(); // 觸發取消
    
    await Assert.ThrowsAsync<OperationCanceledException>(() => task);
}
```

### 整合測試
```csharp
[Test]  
public async Task Should_Return_BadRequest_When_Cancelled()
{
    // 使用 TestServer 發送請求後立即取消
    using var cts = new CancellationTokenSource();
    var response = client.GetAsync("/Processing/sequential", cts.Token);
    cts.Cancel();
    
    var result = await response;
    Assert.AreEqual(HttpStatusCode.BadRequest, result.StatusCode);
}
```

## 🎓 **進階技巧**

### 設定超時
```csharp
using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
await ProcessAsync(cts.Token); // 30 秒後自動取消
```

### 合併多個 Token
```csharp
using var cts = CancellationTokenSource.CreateLinkedTokenSource(
    httpContextToken, 
    applicationShutdownToken
);
```

### 取消回調
```csharp
cancellationToken.Register(() => 
{
    _logger.LogInformation("清理資源...");
    // 執行清理工作
});
```

這個實作指南涵蓋了 CancellationToken 的所有重要面向，遵循這些原則可以建構出穩健、可取消的異步應用程式！
