// rules: RKCPP003
#include <fake_std.h>

namespace Game
{
    int32_t Read(
        // @RKCPP003
        std::vector<int32_t>& first,
        // @RKCPP003
        std::multimap<int32_t, int32_t>& grouped,
        // @RKCPP003
        std::set<int32_t>& seen)
    {
        // @RKCPP003
        std::array<int32_t, 4> header;
        // @RKCPP003
        int32_t raw[4];
        raw[0] = header[0];
        return first[0] + grouped.find(1)->second + (seen.contains(1) ? 1 : 0) + raw[0];
    }
}
