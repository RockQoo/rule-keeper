// rules: RKCPP017 RKCPP018 @RKCPP017=1
#include <fake_std.h>

namespace Inner
{
}

namespace Outer
{
    // @RKCPP018
    using namespace Inner;
}

// using namespace in a comment is fine
inline const char* g_text = "using namespace Inner;";
