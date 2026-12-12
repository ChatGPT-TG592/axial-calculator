// Axial Math Core — linear equation system data model
#pragma once

#include <string>
#include <vector>

#include "axial/errors.hpp"
#include "axial/rational.hpp"

namespace axial {

enum class LinearInputMode {
    Exact,
    Numerical,
};

struct LinearEquation {
    Rational a;
    Rational b;
    Rational c;

    bool isDegenerate() const { return a.isZero() && b.isZero(); }
};

struct LinearVariables {
    std::string first = "x";
    std::string second = "y";
};

struct LinearSystem {
    LinearEquation first;
    LinearEquation second;
    LinearVariables variables;
    LinearInputMode inputMode = LinearInputMode::Exact;
};

enum class LinearSystemStatus {
    Unique,
    NoSolution,
    InfiniteSolutions,
    NumericalUncertain,
};

// Step-by-step solution for learning mode
struct SolutionStep {
    int stepNumber;
    std::string description;      // Human-readable explanation
    std::string mathExpression;   // Mathematical expression for this step
    std::string method;           // "substitution" | "equating" | "addition"
};

struct LinearSystemResult {
    bool ok = false;
    LinearSystemStatus status = LinearSystemStatus::NumericalUncertain;
    AxialError error;
    Rational x;                   // Solution x (if unique)
    Rational y;                   // Solution y (if unique)
    std::vector<SolutionStep> steps; // Step-by-step derivation
};

// Normalizes coefficients while preserving the exact rational values.
// Returns an error rather than throwing for invalid or degenerate systems.
bool normalizeLinearEquation(Rational a, Rational b, Rational c,
                             LinearEquation& out, AxialError& error);

bool normalizeLinearSystem(const LinearEquation& first,
                           const LinearEquation& second,
                           LinearSystem& out,
                           AxialError& error);

// Three solving methods — each returns detailed steps for learning mode
bool solveBySubstitution(const LinearSystem& sys, LinearSystemResult& out);
bool solveByEquating(const LinearSystem& sys, LinearSystemResult& out);
bool solveByAddition(const LinearSystem& sys, LinearSystemResult& out);

// Convenience: auto-detect best method and solve
bool solveLinearSystem(const LinearSystem& sys, LinearSystemResult& out);

}  // namespace axial
