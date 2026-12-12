// Axial Math Core — exact polynomial arithmetic (rational coefficients)
#pragma once

#include <string>
#include <vector>

#include "axial/rational.hpp"
#include "axial/errors.hpp"

namespace axial {

// Polynomial with rational coefficients: p(x) = c0 + c1*x + c2*x^2 + ...
struct Polynomial {
    std::vector<Rational> coeffs;  // coeffs[i] = coefficient of x^i

    Polynomial() = default;
    explicit Polynomial(const std::vector<Rational>& c) : coeffs(trim(c)) {}
    explicit Polynomial(const Rational& c) : coeffs(trim({c})) {}

    static std::vector<Rational> trim(const std::vector<Rational>& c) {
        size_t i = c.size();
        while (i > 0 && c[i - 1].isZero()) --i;
        return std::vector<Rational>(c.begin(), c.begin() + i);
    }

    int degree() const { return (int)coeffs.size() - 1; }
    bool isZero() const { return coeffs.empty(); }
    bool isConstant() const { return degree() <= 0; }
    Rational leading() const { return coeffs.empty() ? Rational::zero() : coeffs.back(); }
    Rational constant() const { return coeffs.empty() ? Rational::zero() : coeffs[0]; }

    // Evaluation at a point (exact rational)
    Rational evaluate(const Rational& x) const;

    // Derivative
    Polynomial derivative() const;

    // Integral (antiderivative with constant term = 0)
    Polynomial integral() const;

    // Polynomial arithmetic
    Polynomial add(const Polynomial& other) const;
    Polynomial sub(const Polynomial& other) const;
    Polynomial mul(const Polynomial& other) const;

    // Division: this = q * divisor + r, returns (quotient, remainder)
    // Both exact rational arithmetic
    std::pair<Polynomial, Polynomial> divmod(const Polynomial& divisor, AxialError& err) const;

    // GCD of polynomials (Euclidean algorithm, exact)
    static Polynomial gcd(Polynomial a, Polynomial b);

    // Normalize: make leading coefficient 1 (monic)
    Polynomial monic() const;

    // Square-free factorization
    std::vector<std::pair<Polynomial, int>> squareFreeFactorization() const;

    // Rational root theorem: find all rational roots
    std::vector<Rational> rationalRoots() const;

    // Exact roots for degree <= 2
    std::vector<std::pair<Rational, int>> exactRoots() const; // (root, multiplicity)

    // All roots (exact for rational, approximate for others)
    struct RootInfo {
        Rational exact;           // exact if rational
        double approxReal;        // approximate real part
        double approxImag;        // approximate imag part (0 for real)
        bool isExactRational;
        int multiplicity;
    };
    std::vector<RootInfo> allRoots() const;

    // ============================================================
    // KURVENDISKUSSION (Curve Discussion)
    // ============================================================

    // Critical points: roots of derivative (exact rational where possible)
    struct CriticalPoint {
        Rational x;               // exact rational if possible
        double approxX;           // approximate for display
        Rational y;               // exact function value
        double approxY;
        bool isExactRational;
        // Classification via second derivative test
        enum class Type { Maximum, Minimum, Saddle, Undetermined } type;
    };
    std::vector<CriticalPoint> criticalPoints() const;

    // Inflection points: roots of second derivative
    struct InflectionPoint {
        Rational x;
        double approxX;
        Rational y;
        double approxY;
        bool isExactRational;
    };
    std::vector<InflectionPoint> inflectionPoints() const;

    // Monotonicity intervals between critical points
    struct MonotonicInterval {
        Rational left;            // interval boundary (or -inf)
        Rational right;           // interval boundary (or +inf)
        bool leftInclusive;
        bool rightInclusive;
        bool isIncreasing;
        double approxLeft;        // for display
        double approxRight;
    };
    std::vector<MonotonicInterval> monotonicity() const;

    // Sign intervals (where polynomial is positive/negative)
    struct SignInterval {
        Rational left;
        Rational right;
        bool leftInclusive;
        bool rightInclusive;
        bool isPositive;
        double approxLeft;
        double approxRight;
    };
    std::vector<SignInterval> signIntervals() const;

    std::string toString(const std::string& var = "x") const;
};

// Full curve discussion result for UI
struct CurveDiscussionResult {
    std::vector<Polynomial::CriticalPoint> criticalPoints;
    std::vector<Polynomial::InflectionPoint> inflectionPoints;
    std::vector<Polynomial::MonotonicInterval> monotonicity;
    std::vector<Polynomial::SignInterval> signIntervals;
    Polynomial derivative;
    Polynomial secondDerivative;
    std::vector<Polynomial::RootInfo> roots;  // includes multiplicities
};

CurveDiscussionResult analyzeCurve(const Polynomial& p);

// Companion functions
Polynomial polyFromCoeffs(const std::vector<Rational>& c);
Polynomial polyFromRoots(const std::vector<Rational>& roots); // (x - r1)(x - r2)...

// Discriminant for quadratic: b^2 - 4ac
Rational discriminant(const Rational& a, const Rational& b, const Rational& c);

}  // namespace axial
