current_timestamp=$(date +%s%N)  # Get current time in nanoseconds
curl -X POST http://localhost:3100/loki/api/v1/push \
-H "Content-Type: application/json" \
-d '{
      "streams": [
        {
          "stream": { "job": "test-jobz" },
          "values": [
            ["'"$current_timestamp"'", "this is a test log"]
          ]
        }
      ]
    }'
