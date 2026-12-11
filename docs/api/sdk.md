# Official SDKs & Client Libraries

Arabic Diraco maintains official client libraries generated directly from the OpenAPI 3.0 specification:

- **TypeScript / Node.js**: [`packages/arabicdiraco-sdk-typescript`](/packages/arabicdiraco-sdk-typescript)
- **Python**: [`packages/arabicdiraco-sdk-python`](/packages/arabicdiraco-sdk-python)
- **iOS / Swift**: [`packages/arabicdiraco-sdk-swift`](/packages/arabicdiraco-sdk-swift)
- **Android / Kotlin**: [`packages/arabicdiraco-sdk-kotlin`](/packages/arabicdiraco-sdk-kotlin)

## Quickstart (TypeScript)
```typescript
import { ArabicDiracoClient } from "@arabicdiraco/sdk";

const client = new ArabicDiracoClient({ apiKey: "arabicdiraco_live_..." });
const { items } = await client.getArticles();
console.log(items);
```

## Quickstart (Python)
```python
from arabicdiraco_sdk import ArabicDiracoClient

client = ArabicDiracoClient(api_key="arabicdiraco_live_...")
news = client.get_articles()
print(news)
```
