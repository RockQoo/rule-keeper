// rules: RKCPP003
#include <fake_std.h>

namespace Game
{
    class Registry
    {
    public:
        size_t Read(Registry& other, int32_t key)
        {
            size_t total = s_entry[key] + Registry::s_entry.size() + _map[key];
            for (auto& pair : other._map)
            {
                total += pair.second;
            }

            return total + other._other[key];
        }

    private:
        // @RKCPP003
        inline static std::map<int32_t, int32_t> s_entry;
        // @RKCPP003
        std::map<int32_t, int32_t> _map;
        std::map<int32_t, int32_t> _other;
    };
}
