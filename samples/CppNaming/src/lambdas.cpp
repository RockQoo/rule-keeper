// rules: RKCPP003
#include <fake_std.h>

namespace Game
{
    int32_t Lambdas(int32_t key)
    {
        auto read = [key](std::map<int32_t, int32_t>& entry) { return entry[key]; };
        auto build = [key]()
        {
            std::map<int32_t, int32_t> local;
            local[key] = 1;
            return local[key];
        };
        std::map<int32_t, int32_t> table;
        table[key] = 1;
        return read(table) + build();
    }
}
