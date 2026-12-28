use std::thread;

struct Job {
    numbers: Vec<i32>,
}

impl Job {
    fn new() -> Job {
        Job { numbers: vec![0; 3] }
    }

    fn run(mut self) {
        self.numbers[0] += 1;
    }
}

fn main() {
    let (sender, receiver) = std::sync::mpsc::sync_channel::<Job>(1);
    let job = Job::new();
    sender.send(job).unwrap();
    println!("{}", job.numbers[0]);
    thread::spawn(move || receiver.recv().unwrap().run()).join().unwrap();
}
