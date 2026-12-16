// rules: RKCPP003
#include <fake_std.h>

namespace Game
{
    int32_t ReadByKey(std::map<int32_t, int32_t>& lookup, int32_t key)
    {
        std::unordered_map<int32_t, int32_t> cache;
        cache[key] = 1;
        cache.insert_or_assign(key, 2);
        std::pmr::map<int32_t, int32_t> score;
        score[key] = 3;
        const auto found = lookup.find(key);
        const auto hit = found != lookup.end() ? found->second : 0;
        const auto has = lookup.contains(key) && lookup.count(key) > 0;
        return hit + lookup.at(key) + (has ? 1 : 0) + cache.at(key) + score[key];
    }

    void Fill(std::map<int32_t, int32_t>& out)
    {
        out[1] = 2;
    }

    // @RKCPP003+2
    void FillAll(
        std::map<int32_t, int32_t>& out)
    {
        out.insert({1, 2});
    }

    class Scores
    {
    public:
        int32_t Read(int32_t key)
        {
            _lookup[key] = 1;
            return _lookup.at(key);
        }

        int32_t ReadAgain(int32_t key);

    private:
        std::map<int32_t, int32_t> _lookup;
    };

    int32_t Scores::ReadAgain(int32_t key)
    {
        return this->_lookup.at(key);
    }
}
