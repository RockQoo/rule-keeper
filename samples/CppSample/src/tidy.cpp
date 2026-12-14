// rules: readability-identifier-naming google-explicit-constructor modernize-use-override cppcoreguidelines-use-enum-class readability-magic-numbers
#include <fake_std.h>

namespace Tidy
{
    // @readability-identifier-naming
    class bad_name
    {
    };

    class Holder
    {
    public:
        // @google-explicit-constructor
        Holder(int32_t value) : _value(value) {}
        int32_t Get() const { return _value + offset_; }

    private:
        int32_t _value;
        // @readability-identifier-naming
        int32_t offset_ = 0;
    };

    class Shape
    {
    public:
        virtual ~Shape() = default;
        virtual void Draw();
    };

    class Circle : public Shape
    {
    public:
        // @modernize-use-override
        virtual void Draw();
    };

    // @cppcoreguidelines-use-enum-class @readability-identifier-naming
    enum Color
    {
        kRed,
    };

    enum class EShape
    {
        Circle,
    };

    // @cppcoreguidelines-use-enum-class
    enum : int32_t
    {
        kSlotCount = 4,
    };

    int32_t Scale(int32_t value)
    {
        // @readability-magic-numbers
        return value * 37;
    }
}
