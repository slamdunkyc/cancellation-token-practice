# Processing API - 可取消的處理服務

重新設計的處理 API，支援順序和並行處理，並具備完整的取消功能。

## 📁 **檔案架構**

```
Controllers/
├── ProcessingController.cs       # 處理控制器 (重新命名)
Services/
├── LargeService.cs              # 處理服務 (支援並行)
cancellation-token.http          # 測試請求
```

## 🚀 **API Endpoints**

### 1. 順序處理 - `GET /Processing/sequential`
- **功能**: 逐步執行 10 個處理步驟
- **時間**: 10 秒 (每步驟 1 秒)
- **特色**: 傳統的逐步處理模式
- **取消**: 在任何步驟都可取消

```http
GET http://localhost:5097/Processing/sequential
```

### 2. 並行處理 - `GET /Processing/parallel`
- **功能**: 同時執行 5 個不同時長的任務
- **時間**: 約 4.4 秒 (最長任務的時間)
- **特色**: 多任務並行執行，展示並行取消
- **取消**: 取消時會中止所有進行中的任務

```http
GET http://localhost:5097/Processing/parallel
```

#### 並行任務詳細：
- 任務 1: 2.4 秒
- 任務 2: 2.8 秒  
- 任務 3: 3.2 秒
- 任務 4: 3.6 秒
- 任務 5: 4.0 秒

## 💡 **實作重點**

### 並行處理的取消機制

```csharp
// 建立多個可取消的任務
var tasks = new List<Task<string>>();
for (int i = 1; i <= 5; i++)
{
    tasks.Add(ProcessSingleTaskAsync(i, cancellationToken));
}

// 等待所有任務完成，任一任務被取消時全部中止
var results = await Task.WhenAll(tasks);
```

### 每個任務內部的取消檢查

```csharp
private async Task<string> ProcessSingleTaskAsync(int taskId, CancellationToken cancellationToken)
{
    var steps = processingTime / 500; // 每 500ms 檢查一次
    
    for (int step = 1; step <= steps; step++)
    {
        cancellationToken.ThrowIfCancellationRequested(); // 定期檢查取消
        await Task.Delay(500, cancellationToken);
    }
}
```

## 🧪 **測試建議**

### 測試順序處理取消
1. 發送 `GET /Processing/sequential`
2. 等待 3-4 秒 (看到幾個步驟完成)
3. 點擊停止按鈕
4. 觀察：處理在當前步驟立即停止

### 測試並行處理取消
1. 發送 `GET /Processing/parallel`
2. 等待 2 秒 (讓部分任務開始)
3. 點擊停止按鈕
4. 觀察：所有進行中的任務都被中止

## 📊 **預期輸出**

### 並行處理成功完成
```json
[
  "任務 1 完成 (處理時間: 2400ms)",
  "任務 2 完成 (處理時間: 2800ms)", 
  "任務 3 完成 (處理時間: 3200ms)",
  "任務 4 完成 (處理時間: 3600ms)",
  "任務 5 完成 (處理時間: 4000ms)"
]
```

### 取消時的回應
```
HTTP 400 Bad Request
"並行處理被取消"
```

## 🎯 **學習重點**

1. **Controller 命名**: 使用 `ProcessingController` 更符合功能
2. **並行取消**: `Task.WhenAll` 搭配 `CancellationToken`
3. **分段檢查**: 長時間任務分段檢查取消請求
4. **資源清理**: 取消時自動清理所有相關任務

這個實作展示了 ASP.NET Core 中順序和並行處理的完整取消機制！
