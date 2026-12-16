// rules: RKCPP003
#include <fake_std.h>

namespace Game
{
    size_t Wrapped(
        // @RKCPP003
        std::map<int32_t, int32_t>& cast,
        // @RKCPP003
        std::map<int32_t, int32_t>& picked,
        std::map<int32_t, int32_t>& other,
        // @RKCPP003
        std::map<int32_t, int32_t>& moved,
        bool isFirst)
    {
        size_t total = cast[1] + picked[1] + other[1] + moved[1];
        for (auto& pair : static_cast<std::map<int32_t, int32_t>&>(cast))
        {
            total += pair.second;
        }

        total += (isFirst ? picked : cast).size();
        total += (std::as_const(moved)).size();
        return total;
    }
}
