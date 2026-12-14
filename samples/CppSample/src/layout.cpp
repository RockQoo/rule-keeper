// rules: RKCPP009 RKCPP010 RKCPP012
#include <fake_std.h>

namespace Layout
{
    // @RKCPP009
    int32_t g_first = 1; // trailing
    int32_t g_second = 2; // NOLINT(readability-magic-numbers)
    const char* g_text = "// not a comment";
    const char* g_raw = R"x(// also " not)x";
    const char g_slash = '/';
    int32_t g_big = 1'000;
    /* block */ int32_t g_third = 3;
#if 1 // directive comment is fine
#endif
    int32_t g_fourth = 4; // alias-ok: kept
    // @RKCPP009
    const char* g_both = "a"; // "b"
    const char* g_multi = R"(

)";

    // @RKCPP010+2


    // @RKCPP012
    const char* g_long = "...................................................................................................";
}
