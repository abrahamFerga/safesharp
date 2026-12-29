fn items(numbers: &[i32]) -> impl Iterator<Item = i32> + '_ {
    numbers.iter().copied()
}

fn main() {
    let mut numbers = vec![1, 2];
    for number in items(&numbers) {
        let all: &mut [i32] = &mut numbers;
        all[1] = number + 1;
    }
}
