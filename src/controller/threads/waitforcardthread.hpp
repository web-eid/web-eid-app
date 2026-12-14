// SPDX-FileCopyrightText: Estonian Information System Authority
// SPDX-License-Identifier: MIT

#pragma once

#include "controllerchildthread.hpp"

#include <optional>

class WaitForCardThread : public ControllerChildThread
{
    Q_OBJECT

public:
    explicit WaitForCardThread(QObject* parent) :
        ControllerChildThread(CommandType(CommandType::INSERT_CARD), parent)
    {
    }

    void stop() { stopSource.request_stop(); }

signals:
    void cardsAvailable(const std::vector<electronic_id::ElectronicID::ptr>& eids);
    void statusUpdate(RetriableError status);

private:
    std::stop_source stopSource;

    void doRun() override
    {
        std::optional<RetriableError> lastStatus;
#ifdef Q_OS_WIN
        bool pendingUnsupportedCard = false;
#endif
        auto onError = [&](std::exception_ptr error) {
            const RetriableError status(error);
            if (status == RetriableError::UNKNOWN_ERROR)
                return false;
#ifdef Q_OS_WIN
            // Give Windows one retry to publish the token certificates before announcing an error.
            const bool unsupported = status == RetriableError::UNSUPPORTED_CARD;
            const bool defer = unsupported && !pendingUnsupportedCard;
            pendingUnsupportedCard = unsupported;
            if (defer)
                return true;
#endif
            if (status != lastStatus) {
                try {
                    std::rethrow_exception(error);
                } catch (const electronic_id::AutoSelectFailed&) {
                    // Waiting for a reader or a supported card is normal.
                } catch (const std::exception& cause) {
                    WARN_RETRIABLE_ERROR(commandType(), status, cause);
                }
                emit statusUpdate(status);
                lastStatus = status;
            }
            return true;
        };
        if (const auto cards = electronic_id::waitForCards(stopSource.get_token(), onError);
            !cards.empty())
            emit cardsAvailable(cards);
    }
};
