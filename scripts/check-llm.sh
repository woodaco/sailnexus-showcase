#!/bin/bash
# LLM health check. Works with any OpenAI-compatible server. Defaults to the
# estate's fleet gate (what SailNexus generation traffic goes through);
# set LLM_URL to check a specific node instead.

set -e

LLM_URL=${LLM_URL:-${LLM_GATE_URL:-"http://llm-gate.example.internal:1236"}}

echo "Checking local LLM server at ${LLM_URL}..."

# Wait for the LLM server to be ready
echo "Waiting for LLM server..."
for i in {1..30}; do
    if curl -s "${LLM_URL}/v1/models" > /dev/null 2>&1; then
        echo "LLM server is ready!"
        break
    fi
    echo "  Attempt $i/30 - waiting 10 seconds..."
    sleep 10
done

if ! curl -s "${LLM_URL}/v1/models" > /dev/null 2>&1; then
    echo "LLM server failed to respond within 300 seconds at ${LLM_URL}"
    echo "Ensure your local LLM server is running and a model is loaded."
    exit 1
fi

# List available models
echo "Available models:"
curl -s "${LLM_URL}/v1/models" | python3 -c "
import sys, json
data = json.load(sys.stdin)
models = data.get('data', [])
if not models:
    print('  WARNING: No models loaded.')
for m in models:
    print(f'  - {m.get(\"id\", \"unknown\")}')
print(f'Total: {len(models)} model(s)')
" 2>/dev/null || echo "  (Could not parse model list)"

# Test model functionality with a simple request
echo "Testing model response..."
RESPONSE=$(curl -s -X POST "${LLM_URL}/v1/chat/completions" \
    -H "Content-Type: application/json" \
    -d '{"model":"_","messages":[{"role":"user","content":"Respond with just OK"}],"max_tokens":5,"temperature":0}' 2>/dev/null)

if echo "$RESPONSE" | python3 -c "import sys,json; d=json.load(sys.stdin); print(d['choices'][0]['message']['content'])" 2>/dev/null | grep -qi "ok"; then
    echo "Model is responding correctly!"
else
    echo "WARNING: Model did not respond as expected. Check that a model is loaded."
fi

echo ""
echo "LLM server is ready at: ${LLM_URL}"
echo "API endpoint: ${LLM_URL}/v1"
