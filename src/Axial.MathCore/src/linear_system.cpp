// Axial Math Core — linear equation system solving methods
#include "axial/linear_system.hpp"

namespace axial {

namespace {

void setLinearError(AxialError& error, const char* token,
                    const char* message, const char* hint) {
    error.kind = ErrorKind::Syntax;
    error.pos = -1;
    error.token = token;
    error.message = message;
    error.hint = hint;
}

void addStep(std::vector<SolutionStep>& steps, int num,
             const std::string& desc, const std::string& math,
             const std::string& method) {
    steps.push_back({num, desc, math, method});
}

std::string ratToStr(const Rational& r) {
    if (r.den == 1) return r.num.toString();
    return r.num.toString() + "/" + r.den.toString();
}

std::string formatEquation(const Rational& a, const Rational& b, const Rational& c,
                           const std::string& xVar, const std::string& yVar) {
    std::string lhs;
    if (!a.isZero()) {
        lhs = ratToStr(a) + xVar;
    }
    if (!b.isZero()) {
        if (!lhs.empty() && b.num.sign() > 0) lhs += " + ";
        else if (!lhs.empty()) lhs += " - ";
        lhs += ratToStr(b.abs()) + yVar;
    }
    if (lhs.empty()) lhs = "0";
    return lhs + " = " + ratToStr(c);
}

}  // namespace

bool normalizeLinearEquation(Rational a, Rational b, Rational c,
                             LinearEquation& out, AxialError& error) {
    error = AxialError{};

    if (a.isZero() && b.isZero() && c.isZero()) {
        setLinearError(error, "0 = 0", "Entartete Gleichung",
                       "Mindestens einen Koeffizienten ungleich null angeben.");
        return false;
    }

    if (a.isZero() && b.isZero()) {
        setLinearError(error, "0 = c", "Widersprüchliche Gleichung",
                       "Eine Gleichung 0 = c mit c ungleich null ist ungültig.");
        return false;
    }

    out.a = a;
    out.b = b;
    out.c = c;
    return true;
}

bool normalizeLinearSystem(const LinearEquation& first,
                           const LinearEquation& second,
                           LinearSystem& out,
                           AxialError& error) {
    error = AxialError{};

    if (!normalizeLinearEquation(first.a, first.b, first.c, out.first, error)) {
        return false;
    }
    if (!normalizeLinearEquation(second.a, second.b, second.c, out.second, error)) {
        return false;
    }

    out.variables = LinearVariables{};
    out.inputMode = LinearInputMode::Exact;
    return true;
}

// ============================================================
// EINSETZUNGSVERFAHREN (Substitution Method)
// ============================================================
bool solveBySubstitution(const LinearSystem& sys, LinearSystemResult& out) {
    out = LinearSystemResult{};
    const auto& eq1 = sys.first;
    const auto& eq2 = sys.second;
    const std::string xVar = sys.variables.first;
    const std::string yVar = sys.variables.second;
    int step = 0;

    Rational det = eq1.a * eq2.b - eq2.a * eq1.b;

    if (det.isZero()) {
        Rational detX = eq1.c * eq2.b - eq2.c * eq1.b;
        if (detX.isZero()) {
            out.status = LinearSystemStatus::InfiniteSolutions;
            out.error.kind = ErrorKind::Domain;
            out.error.message = "Unendlich viele Loesungen (Gleichungen linear abhaengig)";
            out.error.hint = "Die Gleichungen beschreiben dieselbe Gerade.";
        } else {
            out.status = LinearSystemStatus::NoSolution;
            out.error.kind = ErrorKind::Domain;
            out.error.message = "Keine Loesung (parallele Geraden)";
            out.error.hint = "Die Geraden schneiden sich nicht.";
        }
        return false;
    }

    out.status = LinearSystemStatus::Unique;

    if (!eq1.a.isZero()) {
        addStep(out.steps, ++step,
            "Erste Gleichung nach " + xVar + " aufloesen",
            xVar + " = (" + ratToStr(eq1.c) + " - " + ratToStr(eq1.b) + yVar + ") / " + ratToStr(eq1.a),
            "substitution");

        addStep(out.steps, ++step,
            "In zweite Gleichung einsetzen",
            ratToStr(eq2.a) + "*(" + ratToStr(eq1.c) + " - " + ratToStr(eq1.b) + yVar + ")/" + ratToStr(eq1.a) + " + " + ratToStr(eq2.b) + yVar + " = " + ratToStr(eq2.c),
            "substitution");

        Rational yNum = eq1.a * eq2.c - eq2.a * eq1.c;
        Rational yDen = eq1.a * eq2.b - eq2.a * eq1.b;
        out.y = yNum / yDen;

        addStep(out.steps, ++step,
            yVar + " berechnen",
            yVar + " = " + ratToStr(yNum) + " / " + ratToStr(yDen) + " = " + ratToStr(out.y),
            "substitution");

        Rational xNum = eq1.c - eq1.b * out.y;
        out.x = xNum / eq1.a;

        addStep(out.steps, ++step,
            xVar + " durch Rueckeinsetzen berechnen",
            xVar + " = (" + ratToStr(eq1.c) + " - " + ratToStr(eq1.b) + "*" + ratToStr(out.y) + ") / " + ratToStr(eq1.a) + " = " + ratToStr(out.x),
            "substitution");
    } else {
        out.y = eq1.c / eq1.b;
        addStep(out.steps, ++step,
            yVar + " direkt berechnen",
            yVar + " = " + ratToStr(eq1.c) + " / " + ratToStr(eq1.b) + " = " + ratToStr(out.y),
            "substitution");

        Rational xNum = eq2.c - eq2.b * out.y;
        out.x = xNum / eq2.a;

        addStep(out.steps, ++step,
            xVar + " durch Einsetzen in zweite Gleichung berechnen",
            xVar + " = (" + ratToStr(eq2.c) + " - " + ratToStr(eq2.b) + "*" + ratToStr(out.y) + ") / " + ratToStr(eq2.a) + " = " + ratToStr(out.x),
            "substitution");
    }

    out.ok = true;
    return true;
}

// ============================================================
// GLEICHSETZUNGSVERFAHREN (Equating Method)
// ============================================================
bool solveByEquating(const LinearSystem& sys, LinearSystemResult& out) {
    out = LinearSystemResult{};
    const auto& eq1 = sys.first;
    const auto& eq2 = sys.second;
    const std::string xVar = sys.variables.first;
    const std::string yVar = sys.variables.second;
    int step = 0;

    Rational det = eq1.a * eq2.b - eq2.a * eq1.b;

    if (det.isZero()) {
        Rational detX = eq1.c * eq2.b - eq2.c * eq1.b;
        if (detX.isZero()) {
            out.status = LinearSystemStatus::InfiniteSolutions;
            out.error.kind = ErrorKind::Domain;
            out.error.message = "Unendlich viele Loesungen (Gleichungen linear abhaengig)";
            out.error.hint = "Die Gleichungen beschreiben dieselbe Gerade.";
        } else {
            out.status = LinearSystemStatus::NoSolution;
            out.error.kind = ErrorKind::Domain;
            out.error.message = "Keine Loesung (parallele Geraden)";
            out.error.hint = "Die Geraden schneiden sich nicht.";
        }
        return false;
    }

    out.status = LinearSystemStatus::Unique;

    if (!eq1.b.isZero() && !eq2.b.isZero()) {
        addStep(out.steps, ++step,
            "Beide Gleichungen nach " + yVar + " aufloesen",
            yVar + " = (" + ratToStr(eq1.c) + " - " + ratToStr(eq1.a) + xVar + ") / " + ratToStr(eq1.b),
            "equating");
        addStep(out.steps, ++step,
            "",
            yVar + " = (" + ratToStr(eq2.c) + " - " + ratToStr(eq2.a) + xVar + ") / " + ratToStr(eq2.b),
            "equating");

        addStep(out.steps, ++step,
            "Rechte Seiten gleichsetzen",
            "(" + ratToStr(eq1.c) + " - " + ratToStr(eq1.a) + xVar + ") / " + ratToStr(eq1.b) + " = " +
            "(" + ratToStr(eq2.c) + " - " + ratToStr(eq2.a) + xVar + ") / " + ratToStr(eq2.b),
            "equating");

        Rational xNum = eq1.b * eq2.c - eq2.b * eq1.c;
        Rational xDen = eq1.b * eq2.a - eq2.b * eq1.a;
        out.x = xNum / xDen;

        addStep(out.steps, ++step,
            xVar + " berechnen",
            xVar + " = " + ratToStr(xNum) + " / " + ratToStr(xDen) + " = " + ratToStr(out.x),
            "equating");

        Rational yNum = eq1.c - eq1.a * out.x;
        out.y = yNum / eq1.b;

        addStep(out.steps, ++step,
            yVar + " durch Einsetzen berechnen",
            yVar + " = (" + ratToStr(eq1.c) + " - " + ratToStr(eq1.a) + "*" + ratToStr(out.x) + ") / " + ratToStr(eq1.b) + " = " + ratToStr(out.y),
            "equating");
    }
    else if (!eq1.a.isZero() && !eq2.a.isZero()) {
        addStep(out.steps, ++step,
            "Beide Gleichungen nach " + xVar + " aufloesen (da y-Koeffizient null)",
            xVar + " = (" + ratToStr(eq1.c) + " - " + ratToStr(eq1.b) + yVar + ") / " + ratToStr(eq1.a),
            "equating");
        addStep(out.steps, ++step,
            "",
            xVar + " = (" + ratToStr(eq2.c) + " - " + ratToStr(eq2.b) + yVar + ") / " + ratToStr(eq2.a),
            "equating");

        addStep(out.steps, ++step,
            "Rechte Seiten gleichsetzen",
            "(" + ratToStr(eq1.c) + " - " + ratToStr(eq1.b) + yVar + ") / " + ratToStr(eq1.a) + " = " +
            "(" + ratToStr(eq2.c) + " - " + ratToStr(eq2.b) + yVar + ") / " + ratToStr(eq2.a),
            "equating");

        Rational yNum = eq1.a * eq2.c - eq2.a * eq1.c;
        Rational yDen = eq1.a * eq2.b - eq2.a * eq1.b;
        out.y = yNum / yDen;

        addStep(out.steps, ++step,
            yVar + " berechnen",
            yVar + " = " + ratToStr(yNum) + " / " + ratToStr(yDen) + " = " + ratToStr(out.y),
            "equating");

        Rational xNum = eq1.c - eq1.b * out.y;
        out.x = xNum / eq1.a;

        addStep(out.steps, ++step,
            xVar + " durch Einsetzen berechnen",
            xVar + " = (" + ratToStr(eq1.c) + " - " + ratToStr(eq1.b) + "*" + ratToStr(out.y) + ") / " + ratToStr(eq1.a) + " = " + ratToStr(out.x),
            "equating");
    } else {
        setLinearError(out.error, "", "Unerwarteter degenerierter Fall", "");
        return false;
    }

    out.ok = true;
    return true;
}

// ============================================================
// ADDITIONSVERFAHREN / ELIMINATIONSVERFAHREN (Addition/Elimination Method)
// ============================================================
bool solveByAddition(const LinearSystem& sys, LinearSystemResult& out) {
    out = LinearSystemResult{};
    const auto& eq1 = sys.first;
    const auto& eq2 = sys.second;
    const std::string xVar = sys.variables.first;
    const std::string yVar = sys.variables.second;
    int step = 0;

    Rational det = eq1.a * eq2.b - eq2.a * eq1.b;

    if (det.isZero()) {
        Rational detX = eq1.c * eq2.b - eq2.c * eq1.b;
        if (detX.isZero()) {
            out.status = LinearSystemStatus::InfiniteSolutions;
            out.error.kind = ErrorKind::Domain;
            out.error.message = "Unendlich viele Loesungen (Gleichungen linear abhaengig)";
            out.error.hint = "Die Gleichungen beschreiben dieselbe Gerade.";
        } else {
            out.status = LinearSystemStatus::NoSolution;
            out.error.kind = ErrorKind::Domain;
            out.error.message = "Keine Loesung (parallele Geraden)";
            out.error.hint = "Die Geraden schneiden sich nicht.";
        }
        return false;
    }

    out.status = LinearSystemStatus::Unique;

    if (!eq1.b.isZero() && !eq2.b.isZero()) {
        Rational mult1 = eq2.b;
        Rational mult2 = eq1.b;

        addStep(out.steps, ++step,
            "Gleichungen multiplizieren, um " + yVar + " zu eliminieren",
            "(" + ratToStr(mult1) + ")*(" + formatEquation(eq1.a, eq1.b, eq1.c, xVar, yVar) + ")",
            "addition");
        addStep(out.steps, ++step,
            "",
            "(" + ratToStr(mult2) + ")*(" + formatEquation(eq2.a, eq2.b, eq2.c, xVar, yVar) + ")",
            "addition");

        Rational xCoeff = mult1 * eq1.a - mult2 * eq2.a;
        Rational xConst = mult1 * eq1.c - mult2 * eq2.c;

        addStep(out.steps, ++step,
            "Gleichungen subtrahieren (" + yVar + " faellt weg)",
            ratToStr(xCoeff) + xVar + " = " + ratToStr(xConst),
            "addition");

        out.x = xConst / xCoeff;

        addStep(out.steps, ++step,
            xVar + " berechnen",
            xVar + " = " + ratToStr(xConst) + " / " + ratToStr(xCoeff) + " = " + ratToStr(out.x),
            "addition");

        Rational yNum = eq1.c - eq1.a * out.x;
        out.y = yNum / eq1.b;

        addStep(out.steps, ++step,
            yVar + " durch Rueckeinsetzen in erste Gleichung berechnen",
            yVar + " = (" + ratToStr(eq1.c) + " - " + ratToStr(eq1.a) + "*" + ratToStr(out.x) + ") / " + ratToStr(eq1.b) + " = " + ratToStr(out.y),
            "addition");
    }
    else if (!eq1.a.isZero() && !eq2.a.isZero()) {
        Rational mult1 = eq2.a;
        Rational mult2 = eq1.a;

        addStep(out.steps, ++step,
            "Gleichungen multiplizieren, um " + xVar + " zu eliminieren",
            "(" + ratToStr(mult1) + ")*(" + formatEquation(eq1.a, eq1.b, eq1.c, xVar, yVar) + ")",
            "addition");
        addStep(out.steps, ++step,
            "",
            "(" + ratToStr(mult2) + ")*(" + formatEquation(eq2.a, eq2.b, eq2.c, xVar, yVar) + ")",
            "addition");

        Rational yCoeff = mult1 * eq1.b - mult2 * eq2.b;
        Rational yConst = mult1 * eq1.c - mult2 * eq2.c;

        addStep(out.steps, ++step,
            "Gleichungen subtrahieren (" + xVar + " faellt weg)",
            ratToStr(yCoeff) + yVar + " = " + ratToStr(yConst),
            "addition");

        out.y = yConst / yCoeff;

        addStep(out.steps, ++step,
            yVar + " berechnen",
            yVar + " = " + ratToStr(yConst) + " / " + ratToStr(yCoeff) + " = " + ratToStr(out.y),
            "addition");

        Rational xNum = eq1.c - eq1.b * out.y;
        out.x = xNum / eq1.a;

        addStep(out.steps, ++step,
            xVar + " durch Rueckeinsetzen berechnen",
            xVar + " = (" + ratToStr(eq1.c) + " - " + ratToStr(eq1.b) + "*" + ratToStr(out.y) + ") / " + ratToStr(eq1.a) + " = " + ratToStr(out.x),
            "addition");
    } else {
        setLinearError(out.error, "", "Unerwarteter degenerierter Fall", "");
        return false;
    }

    out.ok = true;
    return true;
}

bool solveLinearSystem(const LinearSystem& sys, LinearSystemResult& out) {
    if (sys.first.a.isZero() || sys.first.b.isZero() ||
        sys.second.a.isZero() || sys.second.b.isZero()) {
        return solveBySubstitution(sys, out);
    }
    if (!sys.first.b.isZero() && !sys.second.b.isZero()) {
        return solveByEquating(sys, out);
    }
    return solveByAddition(sys, out);
}

}  // namespace axial
