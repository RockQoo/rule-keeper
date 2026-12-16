// rules: RKCPP003
#include <fake_std.h>

namespace Game
{
    int32_t Init()
    {
        // @RKCPP003
        std::map<int32_t, int32_t> entry{{1, 2}};
        // @RKCPP003
        std::map<int32_t, int32_t> listed = {{1, 2}, {3, 4}};
        std::map<int32_t, int32_t> blank{};
        blank[1] = 2;
        return entry[1] + listed[1] + blank[1];
    }
}
