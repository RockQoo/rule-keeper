// rules: RKCPP003
#include <fake_std.h>

namespace Game
{
    void Keep(const std::map<int32_t, int32_t>& values);
    void Log(const void* value);

    std::map<int32_t, int32_t> Forward(
        std::map<int32_t, int32_t>& message,
        // @RKCPP003
        std::map<int32_t, int32_t>& untouched)
    {
        Log(&message);
        Keep(untouched);
        Keep(std::move(message));
        // @RKCPP003
        std::map<int32_t, int32_t> last = untouched;
        std::swap(last, untouched);
        message[1] = 2;
        return message;
    }
}
