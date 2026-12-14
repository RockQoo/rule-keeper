// rules: RKCPP016
#include <fake_std.h>

namespace Net
{
    class Session
    {
    public:
        using SPtr = std::shared_ptr<Session>;
        using WPtr = std::weak_ptr<Session>;
    };

    struct Packet
    {
    };

    // @RKCPP016
    std::shared_ptr<Session> g_session;
    Session::SPtr g_aliased;
    // @RKCPP016
    std::unique_ptr<Net::Packet> g_packet;
    std::shared_ptr<const Session> g_constSession;
    std::shared_ptr<int32_t> g_number;
    std::shared_ptr<std::string> g_text;
    std::shared_ptr<Session> g_allowed; // alias-ok: test
    // @RKCPP016
    std::vector<std::weak_ptr<Session>> g_watchers;

    template <class T>
    void Hold(std::shared_ptr<T> value);
}
