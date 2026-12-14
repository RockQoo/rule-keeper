// rules: RKCPP002 RKCPP003 RKCPP014
#include <fake_std.h>

namespace Game
{
    // @RKCPP014
    int32_t counter = 0;
    int32_t g_total = 0;
    const int32_t kLimit = 3;

    namespace
    {
        // @RKCPP014
        int32_t hidden = 0;
        int32_t s_hidden = 0;
        // @RKCPP014
        thread_local int32_t perThread = 0;
        thread_local int32_t t_perThread = 0;
    }

    // @RKCPP014
    static int32_t g_wrongStatic = 0;

    // @RKCPP002
    bool g_ready = false;
    bool g_isReady = false;
    constexpr bool kIsDebug = false;
    // @RKCPP002
    constexpr bool kDebug = false;

    // @RKCPP003
    std::vector<int32_t> g_item;
    std::vector<int32_t> g_items;
    std::vector<int32_t> g_children;
    // @RKCPP003
    int32_t g_value[4];
    char g_name[16];

    // @RKCPP002
    bool Ready();
    bool IsReady();
    bool ContainsKey(int32_t key);
    bool TryGetValue(int32_t key, int32_t& value);
    // @RKCPP002
    bool TryParse(int32_t key);

    void Use(bool isEnabled, const std::vector<int32_t>& values)
    {
        // @RKCPP002
        bool done = isEnabled;
        bool hasValues = !values.empty();
        // @RKCPP003
        std::vector<int32_t> result = values;
        std::atomic<bool> isRunning;
        // @RKCPP002
        std::atomic<bool> running;
        // @RKCPP014
        int32_t t_local = 0;
        (void)done;
        (void)hasValues;
        (void)result;
        (void)isRunning;
        (void)running;
        (void)t_local;
    }

    // @RKCPP002
    void Configure(bool verbose);

    struct Settings
    {
        // @RKCPP002
        bool enabled = false;
        bool isVisible = false;
    };

    class Widget
    {
    private:
        // @RKCPP002
        bool _visible = false;
        bool _isVisible = false;
        // @RKCPP003
        std::vector<int32_t> _entry;
        std::vector<int32_t> _entries;
    };

    class Reader
    {
    public:
        virtual ~Reader() = default;
        virtual bool IsDone() const = 0;
        virtual void Read(bool isBlocking) = 0;
    };

    class FileReader final : public Reader
    {
    public:
        bool IsDone() const override;
        void Read(bool blocking) override;
    };
}
