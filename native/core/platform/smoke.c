/* Minimal C ABI check for unimetry-core. Loads the library (dlopen) or links it statically
 * (-DSTATIC_LINK, for iOS), then does one real round trip: version, init, a counter, a span,
 * stats, shutdown. Exit code 0 means every step returned what it should.
 * Build it for the target platform and run it there; see platform/check.sh. */
#include <stdint.h>
#include <stdio.h>
#include <string.h>

#ifndef EXPECT_ABI
#define EXPECT_ABI 3
#endif

#ifdef STATIC_LINK
uint32_t unimetry_abi_version(void);
int32_t unimetry_init(void);
int32_t unimetry_shutdown(void);
int32_t unimetry_metric_instrument(const uint8_t *name, int32_t name_len, const uint8_t *unit, int32_t unit_len, uint32_t kind, uint32_t *out);
int32_t unimetry_metric_series(uint32_t instrument, const void *attributes, int32_t count, uint32_t *out);
int32_t unimetry_metric_record(uint32_t series, double value);
int32_t unimetry_span_register(const uint8_t *name, int32_t name_len, uint32_t *out);
int32_t unimetry_span_start(uint32_t name_id, const void *parent, void *out);
int32_t unimetry_span_end(uint64_t handle);
int32_t unimetry_span_pop(void *out);
int32_t unimetry_stats(void *out);
int32_t unimetry_otlp_json_to_protobuf(uint32_t signal, const uint8_t *json, int32_t length, uint8_t *out, int32_t capacity);
int32_t unimetry_otlp_validate_response(uint32_t signal, const uint8_t *body, int32_t length);
#define LOAD() 0
#define FN(name) name
#else
#ifdef _WIN32
#include <windows.h>
static HMODULE library;
#define OPEN_LIBRARY(path) LoadLibraryA(path)
#define FIND_SYMBOL(name) ((void *)GetProcAddress(library, name))
#define LIBRARY_ERROR() "LoadLibrary failed"
#else
#include <dlfcn.h>
static void *library;
#define OPEN_LIBRARY(path) dlopen(path, RTLD_NOW)
#define FIND_SYMBOL(name) dlsym(library, name)
#define LIBRARY_ERROR() dlerror()
#endif
static uint32_t (*unimetry_abi_version)(void);
static int32_t (*unimetry_init)(void);
static int32_t (*unimetry_shutdown)(void);
static int32_t (*unimetry_metric_instrument)(const uint8_t *, int32_t, const uint8_t *, int32_t, uint32_t, uint32_t *);
static int32_t (*unimetry_metric_series)(uint32_t, const void *, int32_t, uint32_t *);
static int32_t (*unimetry_metric_record)(uint32_t, double);
static int32_t (*unimetry_span_register)(const uint8_t *, int32_t, uint32_t *);
static int32_t (*unimetry_span_start)(uint32_t, const void *, void *);
static int32_t (*unimetry_span_end)(uint64_t);
static int32_t (*unimetry_span_pop)(void *);
static int32_t (*unimetry_stats)(void *);
static int32_t (*unimetry_otlp_json_to_protobuf)(uint32_t, const uint8_t *, int32_t, uint8_t *, int32_t);
static int32_t (*unimetry_otlp_validate_response)(uint32_t, const uint8_t *, int32_t);
#define BIND(name) do { *(void **)&name = FIND_SYMBOL(#name); if (!name) { printf("missing symbol %s\n", #name); return 1; } } while (0)
static int load(const char *path)
{
    library = OPEN_LIBRARY(path);
    if (!library) { printf("load failed: %s\n", LIBRARY_ERROR()); return 1; }
    BIND(unimetry_abi_version); BIND(unimetry_init); BIND(unimetry_shutdown);
    BIND(unimetry_metric_instrument); BIND(unimetry_metric_series); BIND(unimetry_metric_record);
    BIND(unimetry_span_register); BIND(unimetry_span_start); BIND(unimetry_span_end);
    BIND(unimetry_span_pop); BIND(unimetry_stats);
    BIND(unimetry_otlp_json_to_protobuf); BIND(unimetry_otlp_validate_response);
    return 0;
}
#define LOAD() load(argc > 1 ? argv[1] : "libunimetry_core.so")
#endif

#define CHECK(expression) do { if (!(expression)) { printf("FAILED line %d: %s\n", __LINE__, #expression); return 1; } } while (0)

int main(int argc, char **argv)
{
    (void)argc; (void)argv;
    if (LOAD() != 0) { return 1; }
    CHECK(unimetry_abi_version() == EXPECT_ABI);
    const char *json = "{\"resourceLogs\":[{}]}";
    uint8_t protobuf[16];
    CHECK(unimetry_otlp_json_to_protobuf(2, (const uint8_t *)json, (int32_t)strlen(json), NULL, 0) == 2);
    CHECK(unimetry_otlp_json_to_protobuf(2, (const uint8_t *)json, (int32_t)strlen(json), protobuf, 16) == 2);
    CHECK(protobuf[0] == 10 && protobuf[1] == 0);
    CHECK(unimetry_otlp_validate_response(2, NULL, 0) == 0);
    CHECK(unimetry_init() >= 0);

    uint32_t instrument = 0, series = 0, span_name = 0;
    CHECK(unimetry_metric_instrument((const uint8_t *)"smoke.counter", 13, (const uint8_t *)"1", 1, 0, &instrument) == 0);
    CHECK(unimetry_metric_series(instrument, NULL, 0, &series) == 0);
    for (int index = 0; index < 1000; index++) { CHECK(unimetry_metric_record(series, 1.0) == 0); }

    uint64_t started[8], finished[16], stats[32];
    memset(started, 0, sizeof started); memset(finished, 0, sizeof finished); memset(stats, 0, sizeof stats);
    CHECK(unimetry_span_register((const uint8_t *)"smoke.span", 10, &span_name) == 0);
    CHECK(unimetry_span_start(span_name, NULL, started) == 0);
    CHECK(unimetry_span_end(started[0]) == 0);
    CHECK(unimetry_span_pop(finished) == 1);
    CHECK(finished[2] == started[3]); /* span id round trips */
    CHECK(unimetry_stats(stats) == 0);
    CHECK(stats[1] == 1);   /* spans_ended */
    CHECK(stats[10] >= 1);  /* series */
    CHECK(unimetry_shutdown() >= 0);
    printf("OK abi=%d counter=1000 span=1\n", EXPECT_ABI);
    return 0;
}
