# String storage study

Per-shard structures, one writing thread, 256 KiB budget, median of 5 runs. Record header 48 bytes.

## Messages: repeated (average 25 bytes, longest 26)

| design | ns per record | records in 256 KiB | text lost to the limit | gave up |
| --- | ---: | ---: | ---: | ---: |
| fixed 128 | 4.0 | 1489 | 0.0% | 0 |
| fixed 256 | 3.7 | 862 | 0.0% | 0 |
| fixed 512 | 3.8 | 468 | 0.0% | 0 |
| fixed 1024 | 3.9 | 244 | 0.0% | 0 |
| arena (limit 512) | 4.3 | 3591 | 0.0% | 0 |
| arena (limit 2048) | 4.2 | 3591 | 0.0% | 0 |
| hybrid (48 inline + arena, limit 2048) | 4.1 | 1365 (arena holds the spills) | 0.0% | 0 |
| intern (record keeps a 4-byte id) | 13.4 | 5041 (header only) | 0% | 64 distinct stored, 0.0% of lookups refused |

## Messages: templated (average 50 bytes, longest 51)

| design | ns per record | records in 256 KiB | text lost to the limit | gave up |
| --- | ---: | ---: | ---: | ---: |
| fixed 128 | 7.7 | 1489 | 0.0% | 0 |
| fixed 256 | 7.6 | 862 | 0.0% | 0 |
| fixed 512 | 7.7 | 468 | 0.0% | 0 |
| fixed 1024 | 8.0 | 244 | 0.0% | 0 |
| arena (limit 512) | 8.0 | 2674 | 0.0% | 0 |
| arena (limit 2048) | 7.9 | 2674 | 0.0% | 0 |
| hybrid (48 inline + arena, limit 2048) | 9.8 | 1365 (arena holds the spills) | 0.0% | 0 |
| intern (record keeps a 4-byte id) | 34.8 | 5041 (header only) | 0% | 3072 distinct stored, 24.5% of lookups refused |

## Messages: mixed (average 160 bytes, longest 2085)

| design | ns per record | records in 256 KiB | text lost to the limit | gave up |
| --- | ---: | ---: | ---: | ---: |
| fixed 128 | 8.7 | 1489 | 49.5% | 0 |
| fixed 256 | 10.6 | 862 | 36.4% | 0 |
| fixed 512 | 10.3 | 468 | 24.8% | 0 |
| fixed 1024 | 12.3 | 244 | 11.7% | 0 |
| arena (limit 512) | 12.5 | 1560 | 24.8% | 0 |
| arena (limit 2048) | 13.4 | 1260 | 0.0% | 0 |
| hybrid (48 inline + arena, limit 2048) | 18.8 | 1365 (arena holds the spills) | 0.0% | 0 |
| intern (record keeps a 4-byte id) | 77.0 | 5041 (header only) | 0% | 1574 distinct stored, 61.4% of lookups refused |

