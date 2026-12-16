// rules: RKCPP002
#include <fake_std.h>

namespace Game
{
    bool TryRemove(int32_t id);
    bool TryParse(int32_t key, int32_t& value);
    // @RKCPP002
    bool Remove(int32_t id);
    // @RKCPP002
    bool Tryhard(int32_t id);

    template <class C>
    bool TryEncode(const C& in, int32_t& out)
    {
        out = 0;
        return in.empty();
    }

    class Registry
    {
    private:
        // @RKCPP002
        bool _tryReady = false;
    };
}
