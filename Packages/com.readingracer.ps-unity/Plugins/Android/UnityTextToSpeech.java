/*
 * Copyright (c) 2025 Reading Racer Technology Foundation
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
package com.seashells.unitytts;

import android.speech.tts.TextToSpeech;
import android.speech.tts.TextToSpeech.OnInitListener;
import android.speech.tts.UtteranceProgressListener;
import android.util.Log;
import com.unity3d.player.UnityPlayer;
import java.util.concurrent.atomic.AtomicInteger;

public class UnityTextToSpeech extends UtteranceProgressListener implements OnInitListener {
    public static final String DONE_MSG = "DONE";
    public static final String BEGIN_MSG = "BEGIN";
    private static final String TAG = "UnityTextToSpeech";

    private TextToSpeech tts;
    private final String gameObjectName;
    private final String callbackMethodName;

    private volatile boolean isInitialized = false;
    private volatile boolean initFailed = false;

    // Each phrase gets its own id. Only callbacks for the newest phrase reach Unity.
    private final AtomicInteger utteranceCounter = new AtomicInteger(0);
    private volatile String latestUtteranceId = null;

    // Text requested before the engine finished starting up.
    private String pendingText = null;
    private Float pendingRate = null;

    public UnityTextToSpeech(String gameObjectName, String unityMethodName) {
        this.gameObjectName = gameObjectName;
        this.callbackMethodName = unityMethodName;
        this.tts = new TextToSpeech(UnityPlayer.currentActivity, this);
        this.tts.setOnUtteranceProgressListener(this);
    }

    public synchronized void setSpeechRate(float rate) {
        if (tts == null) return;
        if (isInitialized) tts.setSpeechRate(rate);
        else pendingRate = rate;
    }

    public synchronized void speak(String words) {
        if (tts == null || initFailed) {
            // Unity has already set IsSpeaking = true, so always answer.
            sendToUnity(DONE_MSG);
            return;
        }
        if (!isInitialized) {
            pendingText = words; // spoken in onInit
            return;
        }
        speakNow(words);
    }

    private void speakNow(String words) {
        String id = "rr_" + utteranceCounter.incrementAndGet();
        latestUtteranceId = id;
        int result = tts.speak(words, TextToSpeech.QUEUE_FLUSH, null, id);
        if (result != TextToSpeech.SUCCESS) {
            Log.w(TAG, "speak() failed: " + result);
            latestUtteranceId = null;
            sendToUnity(DONE_MSG);
        }
    }

    public boolean isSpeaking() {
        return isInitialized && tts != null && tts.isSpeaking();
    }

    @Override
    public synchronized void onInit(int status) {
        Log.i(TAG, "onInit: " + status);
        if (status != TextToSpeech.SUCCESS) {
            initFailed = true;
            if (pendingText != null) {
                pendingText = null;
                sendToUnity(DONE_MSG);
            }
            return;
        }
        isInitialized = true;
        if (pendingRate != null) {
            tts.setSpeechRate(pendingRate);
            pendingRate = null;
        }
        if (pendingText != null) {
            String text = pendingText;
            pendingText = null;
            speakNow(text);
        }
    }

    private boolean isLatest(String utteranceId) {
        return utteranceId != null && utteranceId.equals(latestUtteranceId);
    }

    @Override
    public void onStart(String utteranceId) {
        if (isLatest(utteranceId)) sendToUnity(BEGIN_MSG);
    }

    @Override
    public void onDone(String utteranceId) {
        if (isLatest(utteranceId)) sendToUnity(DONE_MSG);
    }

    // Android 6+ calls this, not onDone, when a phrase is cut off or stopped.
    @Override
    public void onStop(String utteranceId, boolean interrupted) {
        if (isLatest(utteranceId)) sendToUnity(DONE_MSG);
    }

    @Deprecated
    @Override
    public void onError(String utteranceId) {
        if (isLatest(utteranceId)) sendToUnity(DONE_MSG);
    }

    @Override
    public void onError(String utteranceId, int errorCode) {
        Log.w(TAG, "onError " + utteranceId + " code " + errorCode);
        if (isLatest(utteranceId)) sendToUnity(DONE_MSG);
    }

    private void sendToUnity(String msg) {
        UnityPlayer.UnitySendMessage(gameObjectName, callbackMethodName, msg);
    }

    public synchronized void releaseTTS() {
        if (tts != null) {
            latestUtteranceId = null;
            tts.stop();
            tts.shutdown();
            tts = null;
        }
    }
}