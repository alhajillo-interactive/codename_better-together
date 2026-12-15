// Animation QA of the camper (Docs/animacion-ik/manual-calidad.md, tests 2-13 of section 2.4). The machinery lives in
// Assembly-CSharp (Scripts/Diagnostics/AnimQa, editor only) and is reached by reflection: an asmdef cannot reference
// Assembly-CSharp. Each test builds its own arena in a scene created at runtime (nothing saved), runs the real camper
// prefab without Fusion, writes CSV + markdown to Logs/anim-qa/<date>/ (or $ANIM_QA_OUT) and fails if any metric of
// section 2.3 is out of its threshold. T99 writes resumen.md from every test's report. Run them all: Tools/anim-qa.ps1.
using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace BetterTogether.Tests
{
    public class CamperAnimQaTests
    {
        private const string SuiteType = "BetterTogether.Diagnostics.AnimQa.AnimQaSuite, Assembly-CSharp";
        private const int TimeoutMs = 3600000;

        private static IEnumerator Run(string id)
        {
            var type = Type.GetType(SuiteType);
            if (type == null)
            {
                Assert.Ignore("AnimQaSuite no está disponible (solo existe en el editor).");
                yield break;
            }

            var routine = (IEnumerator)type.GetMethod("Run", BindingFlags.Public | BindingFlags.Static).Invoke(null, new object[] { id });
            yield return routine;
            var failure = (string)type.GetProperty("LastFailure", BindingFlags.Public | BindingFlags.Static).GetValue(null);
            if (!string.IsNullOrEmpty(failure))
                Assert.Fail(failure);
        }

        [UnityTest, Timeout(TimeoutMs)] public IEnumerator T02_ClipAislado() => Run("02");
        [UnityTest, Timeout(TimeoutMs)] public IEnumerator T03_EstadoPorEstado() => Run("03");
        [UnityTest, Timeout(TimeoutMs)] public IEnumerator T04_MatrizDeTransiciones() => Run("04");
        [UnityTest, Timeout(TimeoutMs)] public IEnumerator T05_Interrupciones() => Run("05");
        [UnityTest, Timeout(TimeoutMs)] public IEnumerator T06_BotonesEnRafaga() => Run("06");
        [UnityTest, Timeout(TimeoutMs)] public IEnumerator T07_Terreno() => Run("07");
        [UnityTest, Timeout(TimeoutMs)] public IEnumerator T08_PesoDelIK() => Run("08");
        [UnityTest, Timeout(TimeoutMs)] public IEnumerator T09_DesactivarYActivar() => Run("09");
        [UnityTest, Timeout(TimeoutMs)] public IEnumerator T12_PosesDeReferencia() => Run("12");
        [UnityTest, Timeout(TimeoutMs)] public IEnumerator T13_CostoDelIK() => Run("13");
        [UnityTest, Timeout(TimeoutMs)] public IEnumerator T99_Resumen() => Run("99");
    }
}
