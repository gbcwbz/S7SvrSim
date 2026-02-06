from abc import ABC


class S7DB(ABC):
    pass
    

class S7MB(ABC):

    pass

class S7IB(ABC):

    pass

class S7QB(ABC):

    pass

class Logger(ABC):

    pass

class CancellationToken(ABC):
    pass

class S7Context(ABC):
    DBService: S7DB 
    MB: S7MB
    IB: S7IB
    QB: S7QB
    Logger: Logger
    CancellationToken: CancellationToken