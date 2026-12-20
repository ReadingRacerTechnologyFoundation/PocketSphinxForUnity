/*
 * Copyright (c) 2026 Reading Racer Technology Foundation
 *
 * This file is part of ReadingRacerTechnologyFoundation/PocketSphinxForUnity
 *
 * SPDX-License-Identifier: LGPL-3.0-or-later
 *
 * This software is distributed without any warranty.
 * See the LICENSE file in the project root for full terms.
 *
 * This source may contain or make use of third-party components,
 * including PocketSphinx and SphinxBase, which are licensed separately.
 * See THIRD_PARTY_LICENSES.txt for details.
 */
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using NUnit.Framework;

namespace Rrtf.Tests
{
	/// <summary>
	/// The FSG text BuildFsg and BuildClozeFsg write. No decoder is used.
	/// </summary>
	public class FsgTextTests
	{
		private static readonly string[] SENTENCE = { "THE", "DOG", "RAN", "TO", "THE", "BIG", "RED", "BARN" };
		private static readonly Func<string, bool> NO_WORDS = word => false;

		private struct Transition
		{
			public int From;
			public int To;
			public double Probability;
			public string Word;
		}

		#region BuildFsg

		[TestCase(0)]
		[TestCase(3)]
		[TestCase(7)]
		public void BuildFsg_Header(int startIndex)
		{
			string fsg = BasicFSGRecognizer.BuildFsg(SENTENCE, startIndex, 0.5, NO_WORDS);
			string[] lines = fsg.Split('\n');

			Assert.That(lines[0], Is.EqualTo("FSG_BEGIN sentence"));
			Assert.That(lines[1], Is.EqualTo("NUM_STATES " + (SENTENCE.Length + 1)));
			Assert.That(lines[2], Is.EqualTo("START_STATE " + startIndex));
			Assert.That(lines[3], Is.EqualTo("FINAL_STATE " + SENTENCE.Length));
		}

		/// <summary>
		/// the native parsers expect \n, and the in memory parser crashes without a final newline
		/// </summary>
		[Test]
		public void BuildFsg_UsesNewlinesOnly_AndEndsWithNewline()
		{
			string fsg = BasicFSGRecognizer.BuildFsg(SENTENCE, 0, 0.5, NO_WORDS);

			Assert.That(fsg, Does.Not.Contain("\r"));
			Assert.That(fsg, Does.EndWith("FSG_END\n"));
		}

		[Test]
		public void BuildFsg_EachWordMovesToTheNextState()
		{
			List<Transition> transitions = Transitions(BasicFSGRecognizer.BuildFsg(SENTENCE, 0, 0.5, NO_WORDS));

			for (int i = 0; i < SENTENCE.Length; i++)
				Assert.That(transitions.Any(t => t.From == i && t.To == i + 1 && t.Word == SENTENCE[i]), $"no transition for {SENTENCE[i]} at {i}");
		}

		[Test]
		public void BuildFsg_EveryStateCanSkipItsWord_AndRestart()
		{
			List<Transition> transitions = Transitions(BasicFSGRecognizer.BuildFsg(SENTENCE, 0, 0.5, NO_WORDS));

			for (int i = 0; i < SENTENCE.Length; i++)
			{
				Assert.That(transitions.Any(t => t.From == i && t.To == i + 1 && t.Word == ""), $"state {i} can't skip");
				if (i > 0)
					Assert.That(transitions.Any(t => t.From == i && t.To == 0 && t.Word == ""), $"state {i} can't restart");
			}

			Assert.That(transitions.Any(t => t.From == SENTENCE.Length && t.To == 0 && t.Word == ""), "final state can't restart");
		}

		[TestCase(0)]
		[TestCase(3)]
		public void BuildFsg_FirstWordDistractors_OnlyOnTheStartState(int startIndex)
		{
			List<Transition> distractors = Transitions(BasicFSGRecognizer.BuildFsg(SENTENCE, startIndex, 0.5, NO_WORDS))
				.Where(t => t.Word.StartsWith("MISC_")).ToList();

			Assert.That(distractors, Is.Not.Empty);
			Assert.That(distractors.All(t => t.From == startIndex && t.To == startIndex));
		}

		[Test]
		public void BuildFsg_LongWords_GetDistractorSelfLoops()
		{
			List<Transition> transitions = Transitions(BasicFSGRecognizer.BuildFsg(SENTENCE, 0, 0.5, NO_WORDS));
			const int DOG = 1;

			string[] expected =
			{
				BasicFSGRecognizer.calculateNonsenseWord("DOG"),
				BasicFSGRecognizer.calculateSemiWord("DOG"),
				BasicFSGRecognizer.calculateMaybeYesWord("DOG"),
				BasicFSGRecognizer.calculateMaybeYesNewVowelsWord("DOG")
			};

			foreach (string distractor in expected)
				Assert.That(transitions.Any(t => t.From == DOG && t.To == DOG && t.Word == distractor), distractor);
		}

		[Test]
		public void BuildFsg_TheAndShortWords_GetNoDistractors()
		{
			string[] sentence = { "THE", "TO", "A" };
			List<Transition> transitions = Transitions(BasicFSGRecognizer.BuildFsg(sentence, 1, 0.5, NO_WORDS));

			foreach (string word in sentence)
				Assert.That(transitions.Any(t => t.Word == BasicFSGRecognizer.calculateNonsenseWord(word)), Is.False, word);
		}

		[Test]
		public void BuildFsg_StartAndEndWords_OnlyWhenInTheDictionary()
		{
			const int DOG = 1;
			string with = BasicFSGRecognizer.BuildFsg(SENTENCE, 0, 0.5, word => word == "START_DOG" || word == "END_DOG");
			List<Transition> transitions = Transitions(with);

			foreach (string partial in new[] { "START_DOG", "END_DOG" })
			{
				Assert.That(transitions.Any(t => t.From == DOG && t.To == DOG && t.Word == partial), partial + " self loop");
				Assert.That(transitions.Any(t => t.From == DOG && t.To == DOG + 1 && t.Word == partial), partial + " resume");
			}

			// look at the transition words only: the header's START_STATE also contains "START_"
			List<Transition> without = Transitions(BasicFSGRecognizer.BuildFsg(SENTENCE, 0, 0.5, NO_WORDS));
			Assert.That(without.Where(t => t.Word.StartsWith("START_") || t.Word.StartsWith("END_")), Is.Empty);
		}

		[Test]
		public void BuildFsg_The_NeverGetsStartOrEndWords()
		{
			string fsg = BasicFSGRecognizer.BuildFsg(SENTENCE, 0, 0.5, word => true);

			Assert.That(fsg, Does.Not.Contain("START_THE").And.Not.Contain("END_THE"));
		}

		/// <summary>
		/// a probability of 0 (or a malformed one) makes the FSG fail to load
		/// </summary>
		[TestCase(-1.0)]
		[TestCase(0.0)]
		[TestCase(0.5)]
		[TestCase(1.0)]
		[TestCase(2.0)]
		public void BuildFsg_AllProbabilitiesAreValid(double forgiveness)
		{
			foreach (string[] sentence in new[] { SENTENCE, new[] { "DOG" } })
			{
				foreach (Transition t in Transitions(BasicFSGRecognizer.BuildFsg(sentence, 0, forgiveness, word => true)))
				{
					Assert.That(t.Probability, Is.GreaterThan(0.0).And.LessThanOrEqualTo(1.0), $"{t.From} {t.To} {t.Word}");
				}
			}
		}

		[Test]
		public void BuildFsg_SameInput_SameOutput()
		{
			Assert.That(BasicFSGRecognizer.BuildFsg(SENTENCE, 2, 0.5, NO_WORDS),
				Is.EqualTo(BasicFSGRecognizer.BuildFsg(SENTENCE, 2, 0.5, NO_WORDS)));
		}

		/// <summary>
		/// sphinxbase reads probabilities with a '.' decimal point, so the FSG must not depend on the user's language settings
		/// </summary>
		[TestCase("de-DE")]
		[TestCase("fr-FR")]
		public void BuildFsg_DoesNotDependOnCulture(string culture)
		{
			string invariant = WithCulture(CultureInfo.InvariantCulture, () => BasicFSGRecognizer.BuildFsg(SENTENCE, 0, 0.5, NO_WORDS));
			string localized = WithCulture(new CultureInfo(culture), () => BasicFSGRecognizer.BuildFsg(SENTENCE, 0, 0.5, NO_WORDS));

			Assert.That(localized, Is.EqualTo(invariant));
		}

		#endregion

		#region BuildClozeFsg

		[Test]
		public void BuildClozeFsg_AnyWordMovesToTheFinalState()
		{
			string[] words = { "DOG", "BARN", "RED", "CAT" };
			string fsg = BasicFSGRecognizer.BuildClozeFsg(words, 0.5);
			string[] lines = fsg.Split('\n');
			List<Transition> transitions = Transitions(fsg);

			Assert.That(lines[1], Is.EqualTo("NUM_STATES 2"));
			Assert.That(lines[2], Is.EqualTo("START_STATE 0"));
			Assert.That(lines[3], Is.EqualTo("FINAL_STATE 1"));
			Assert.That(fsg, Does.EndWith("FSG_END\n"));

			List<Transition> wordTransitions = transitions.Where(t => t.Word != "").ToList();
			Assert.That(wordTransitions.Select(t => t.Word), Is.EquivalentTo(words));
			Assert.That(wordTransitions.All(t => t.From == 0 && t.To == 1));
			Assert.That(wordTransitions.Select(t => t.Probability).Distinct().Count(), Is.EqualTo(1), "words should be equally likely");
			Assert.That(transitions.Any(t => t.From == 1 && t.To == 0 && t.Word == ""), "can't restart");
		}

		[TestCase(-1.0)]
		[TestCase(0.0)]
		[TestCase(1.0)]
		[TestCase(2.0)]
		public void BuildClozeFsg_AllProbabilitiesAreValid(double forgiveness)
		{
			foreach (Transition t in Transitions(BasicFSGRecognizer.BuildClozeFsg(new[] { "DOG", "CAT" }, forgiveness)))
				Assert.That(t.Probability, Is.GreaterThan(0.0).And.LessThanOrEqualTo(1.0), $"{t.From} {t.To} {t.Word}");
		}

		[Test]
		public void BuildClozeFsg_DoesNotDependOnCulture()
		{
			string[] words = { "DOG", "CAT", "RED" };
			string invariant = WithCulture(CultureInfo.InvariantCulture, () => BasicFSGRecognizer.BuildClozeFsg(words, 0.5));
			string localized = WithCulture(new CultureInfo("de-DE"), () => BasicFSGRecognizer.BuildClozeFsg(words, 0.5));

			Assert.That(localized, Is.EqualTo(invariant));
		}

		#endregion

		#region RenormalizeForgiveness

		[TestCase(-1.0, 0.00144115)]
		[TestCase(0.0, 0.00144115)]
		[TestCase(0.2, 0.1)]
		[TestCase(0.5, 0.5)]
		[TestCase(1.0, 0.99855885)]  // clamped to 0.99, index 99
		[TestCase(2.0, 0.99855885)]
		public void RenormalizeForgiveness_ClampsAndMaps(double forgiveness, double expected)
		{
			Assert.That(BasicFSGRecognizer.RenormalizeForgiveness(forgiveness), Is.EqualTo(expected).Within(1e-9));
		}

		[Test]
		public void RenormalizeForgiveness_IsIncreasing()
		{
			double last = 0;
			for (int i = 1; i <= 99; i++)
			{
				double current = BasicFSGRecognizer.RenormalizeForgiveness(i / 100.0);
				Assert.That(current, Is.GreaterThan(last), "at " + (i / 100.0));
				last = current;
			}
		}

		#endregion

		private static List<Transition> Transitions(string fsg)
		{
			List<Transition> transitions = new List<Transition>();

			foreach (string line in fsg.Split('\n'))
			{
				if (!line.StartsWith("TRANSITION "))
					continue;

				string[] parts = line.Split(' ');
				Assert.That(double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out double probability),
					"probability is not a number: " + line);

				transitions.Add(new Transition
				{
					From = int.Parse(parts[1]),
					To = int.Parse(parts[2]),
					Probability = probability,
					Word = parts.Length > 4 ? parts[4] : ""
				});
			}

			return transitions;
		}

		private static string WithCulture(CultureInfo culture, Func<string> build)
		{
			CultureInfo previous = Thread.CurrentThread.CurrentCulture;
			try
			{
				Thread.CurrentThread.CurrentCulture = culture;
				return build();
			}
			finally
			{
				Thread.CurrentThread.CurrentCulture = previous;
			}
		}
	}
}
