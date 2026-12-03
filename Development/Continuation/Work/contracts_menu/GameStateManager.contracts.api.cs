        // Shared read-only eligibility. Keep acceptance and board controls on one rule.
        public bool CanAcceptContract(int index)
        {
            return index >= 0 && index < Contracts.Length && ActiveContractIndex < 0 &&
                (CompletedMask & (1 << index)) == 0 && !(index == 4 && ElevatorRepaired);
        }

        public bool AcceptContract(int index)
        {
            if (!CanAcceptContract(index)) return false;
            ActiveContractIndex = index;
            if(index==3) DefenseElapsed=0;
            ActiveContractTimer = Contracts[index].DurationSeconds;
            _earnedAtAcceptance = TotalEarned;
            RequestBanner(LocalizationDB.FormatT("Контракт принят: {0}", "Contract accepted: {0}", LocalizationDB.Tr(Contracts[index].TitleRu)));
            CheckCashObjective();
            return true;
        }
